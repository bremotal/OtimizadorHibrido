using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using OtimizadorHibrido.Expressoes;
namespace OtimizadorHibrido;

public class Linha
{
    public static Action<Linha, string, string>? Renomeada;
    string tag = "";
    public string Tag
    {
        get => tag;
        set { var antiga = tag; tag = (value ?? "").Trim(); Renomeada?.Invoke(this, antiga, tag); }
    }
    public string Descricao { get; set; } = "";
    public string Unidade { get; set; } = "";
    public double Minimo { get; set; }
    public double Maximo { get; set; } = 100;
    public bool Inteira { get; set; }
}

public record Projeto(List<Linha> Linhas, string Objetivo, string Restricoes, int Sentido, int Tipo);

public partial class MainWindow : Window
{
    readonly ObservableCollection<Linha> linhas = new();
    CancellationTokenSource? cancelar;
    TextBox? alvo;

    public MainWindow()
    {
        InitializeComponent();
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Linha.Renomeada = Renomear;
        linhas.CollectionChanged += (_, _) => Chips_Atualizar();
        Grade.ItemsSource = linhas;
        Tipo_Changed(this, null!);
        Exemplo_Click(this, null!);
    }

    void Renomear(Linha linha, string antiga, string nova)
    {
        if (antiga != "" && Regex.IsMatch(nova, "^[A-Za-z][A-Za-z0-9_]*$")
            && !linhas.Any(l => l != linha && (Igual(l.Tag, antiga) || Igual(l.Tag, nova))))
        {
            string Trocar(string t) => Regex.Replace(t, $@"(?<![A-Za-z0-9_.]){Regex.Escape(antiga)}(?![A-Za-z0-9_])",
                nova, RegexOptions.IgnoreCase);
            Objetivo.Text = Trocar(Objetivo.Text);
            Restricoes.Text = Trocar(Restricoes.Text);
        }
        Chips_Atualizar();
    }
    static bool Igual(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    void Chips_Atualizar()
    {
        Chips.Children.Clear();
        foreach (var l in linhas.Where(l => l.Tag != ""))
        {
            var b = new Button { Content = l.Tag, Margin = new Thickness(0, 0, 4, 4), Padding = new Thickness(8, 1, 8, 1), Focusable = false };
            b.Click += (_, _) => { var t = alvo ?? Objetivo; t.SelectedText = l.Tag; t.CaretIndex = t.SelectionStart + l.Tag.Length; t.Focus(); };
            Chips.Children.Add(b);
        }
    }

    void Foco(object sender, RoutedEventArgs e) => alvo = (TextBox)sender;
    void Tipo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (Grade != null) Grade.Columns[5].Visibility = Tipo.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;
    }
    void Confirmar() => Grade.CommitEdit(DataGridEditingUnit.Row, true);
    void Adicionar_Click(object sender, RoutedEventArgs e)
    {
        Confirmar();
        int k = 1;
        while (linhas.Any(l => Igual(l.Tag, "VAR" + k))) k++;
        linhas.Add(new Linha { Tag = "VAR" + k });
    }
    void Remover_Click(object sender, RoutedEventArgs e)
    {
        Confirmar();
        foreach (var l in Grade.SelectedItems.OfType<Linha>().ToList()) linhas.Remove(l);
    }

    void Carregar(Projeto p)
    {
        Confirmar();
        linhas.Clear();
        foreach (var l in p.Linhas) linhas.Add(l);
        Objetivo.Text = p.Objetivo; Restricoes.Text = p.Restricoes;
        Sentido.SelectedIndex = p.Sentido; Tipo.SelectedIndex = p.Tipo;
        Resultado.ItemsSource = null; Valor.Text = "—"; Situacao.Text = ""; Menor.Text = "Menor possível: —"; Maior.Text = "Maior possível: —";
    }
    void Novo_Click(object sender, RoutedEventArgs e) => Carregar(new(new(), "", "", 0, 0));
    void Exemplo_Click(object sender, RoutedEventArgs e) => Carregar(new(new()
    {
        new() { Tag = "VEL", Descricao = "Velocidade média", Unidade = "km/h", Minimo = 40, Maximo = 100 },
        new() { Tag = "NVIAG", Descricao = "Quantidade de viagens", Minimo = 1, Maximo = 20, Inteira = true }
    }, "NVIAG * (400*(0.15 + 0.00005*VEL^2)*6 + 400/VEL*150)", "NVIAG*28 >= 100", 0, 2));

    void Salvar_Click(object sender, RoutedEventArgs e)
    {
        Confirmar();
        var d = new SaveFileDialog { Filter = "Projeto|*.otm.json" };
        if (d.ShowDialog() != true) return;
        var p = new Projeto(linhas.ToList(), Objetivo.Text, Restricoes.Text, Sentido.SelectedIndex, Tipo.SelectedIndex);
        try { File.WriteAllText(d.FileName, JsonSerializer.Serialize(p, new JsonSerializerOptions { WriteIndented = true })); }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }
    void Abrir_Click(object sender, RoutedEventArgs e)
    {
        var d = new OpenFileDialog { Filter = "Projeto|*.otm.json" };
        if (d.ShowDialog() != true) return;
        try { Carregar(JsonSerializer.Deserialize<Projeto>(File.ReadAllText(d.FileName))!); }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }
    void Parar_Click(object sender, RoutedEventArgs e) => cancelar?.Cancel();

    async void Rodar_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Confirmar();
            var tags = new TabelaTags();
            var vars = new List<VariavelDecisao>();
            var itens = linhas.Where(l => l.Tag != "").ToList();
            foreach (var l in itens)
            {
                if (l.Minimo > l.Maximo) throw new InvalidOperationException($"{l.Tag}: Mínimo maior que Máximo.");
                if (l.Minimo == l.Maximo) { tags.Adicionar(l.Tag, new Num(l.Minimo)); continue; }
                bool inteira = Tipo.SelectedIndex == 1 || (Tipo.SelectedIndex == 2 && l.Inteira);
                tags.Adicionar(l.Tag, new Var(vars.Count));
                vars.Add(new(l.Tag, l.Minimo, l.Minimo, l.Maximo, inteira));
            }
            if (vars.Count == 0) throw new InvalidOperationException("Inclua ao menos uma variável com Mínimo menor que Máximo.");
            var nos = Restricoes.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(r => Parser.Restricao(r, tags)).ToList();
            var objetivo = Parser.Analisar(Objetivo.Text, tags);
            var p = new ProblemaOtimizacao("Projeto", SentidoOtimizacao.Minimizar, vars, objetivo.Avaliar,
                nos.Select(n => (Func<double[], double>)n.Avaliar).ToList());
            double segundos = double.Parse(Tempo.Text, CultureInfo.InvariantCulture);

            cancelar = new();
            var token = cancelar.Token;
            BtnRodar.IsEnabled = false; BtnParar.IsEnabled = true;
            Resultado.ItemsSource = null; Valor.Text = "..."; Situacao.Text = "";
            var progresso = new Progress<string>(m => Status.Text = m);

            Prova Calcular(SentidoOtimizacao sentido)
            {
                var q = p with { Sentido = sentido };
                var sol = MotorGlobal.Resolver(q, segundos, progresso, token);
                ((IProgress<string>)progresso).Report("Conferindo se existe resultado melhor...");
                return ProvaGlobal.Provar(q, objetivo, nos, sol.Viol <= 1e-3 ? sol.X : null, segundos, token);
            }
            var (menor, maior) = await Task.Run(() =>
                (Calcular(SentidoOtimizacao.Minimizar), Calcular(SentidoOtimizacao.Maximizar)));

            var br = CultureInfo.GetCultureInfo("pt-BR");
            string Texto(Prova r) => r.X == null
                ? (r.Provado ? "não existe (as condições são impossíveis)" : "não encontrado")
                : r.F.ToString("N2", br) + (r.Provado ? " ✔ garantido" : " (não garantido)");
            Menor.Text = "Menor possível: " + Texto(menor);
            Maior.Text = "Maior possível: " + Texto(maior);

            var m = Sentido.SelectedIndex == 0 ? menor : maior;
            if (m.X == null)
            {
                Valor.Text = "—";
                Situacao.Text = m.Provado ? "Não há solução: revise as condições e os limites."
                    : "Nenhuma solução encontrada. Aumente o tempo ou revise as condições.";
            }
            else
            {
                Valor.Text = m.F.ToString("N2", br);
                Situacao.Text = m.Provado ? "✔ Ótimo global: não existe resultado melhor (margem de 0,01%)."
                    : "Melhor encontrado, ainda sem garantia. " + (double.IsFinite(m.Limite)
                        ? $"Nenhuma solução pode passar de {m.Limite.ToString("N2", br)}." : "Não foi possível calcular o limite.");
                Resultado.ItemsSource = vars.Select((v, i) => new
                {
                    Item = itens.First(l => l.Tag == v.Nome) is var l && l.Descricao != "" ? l.Descricao : v.Nome,
                    Valor = Math.Round(m.X[i], 4).ToString(br),
                    itens.First(z => z.Tag == v.Nome).Unidade
                }).ToList();
            }
            Status.Text = "Concluído";
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Verifique os dados"); }
        finally { BtnRodar.IsEnabled = true; BtnParar.IsEnabled = false; }
    }
}
