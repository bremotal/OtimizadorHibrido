using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Otimizador.Core;
using Otimizador.Expressoes;
using Otimizador.Modelos;
using Otimizador.Motor;
namespace Otimizador.App;

public class Linha : INotifyPropertyChanged
{
    // A janela valida a nova TAG e reescreve as fórmulas; se recusar, a grade volta ao valor antigo.
    public static Func<Linha, string, string, bool>? RenomearValidando;
    public static Action? RenomeacaoConcluida;
    string tag = "";
    public event PropertyChangedEventHandler? PropertyChanged;
    public string Tag
    {
        get => tag;
        set
        {
            var nova = (value ?? "").Trim();
            if (nova == tag) return;
            var antiga = tag;
            if (RenomearValidando != null && !RenomearValidando(this, antiga, nova))
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Tag)));
                return;
            }
            tag = nova;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Tag)));
            RenomeacaoConcluida?.Invoke();
        }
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
    readonly Dictionary<string, TextBox> camposModelo = new();
    CancellationTokenSource? cancelar;
    TextBox? alvo;
    IModeloNegocio? modeloSelecionado;
    IModeloNegocio? modeloAtivo;
    Dictionary<string, double>? entradasAtivas;
    ModeloGerado? geradoAtivo;
    bool calculoGuiado;

    public MainWindow()
    {
        InitializeComponent();
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Linha.RenomearValidando = Renomear;
        Linha.RenomeacaoConcluida = Chips_Atualizar;
        linhas.CollectionChanged += (_, _) => Chips_Atualizar();
        Grade.ItemsSource = linhas;
        Tipo_Changed(this, null!);
        Exemplo_Click(this, null!);
        InicializarGuiado();
        ModoAbas.SelectedIndex = 0; // abre no modo guiado para quem não conhece fórmulas
    }

    bool Renomear(Linha linha, string antiga, string nova)
    {
        if (antiga == "") return true; // carga inicial, exemplo ou nova linha
        if (!Regex.IsMatch(nova, "^[A-Za-z][A-Za-z0-9_]*$"))
        {
            Status.Text = $"TAG inválida: '{nova}'. Use letras, números e _, começando por letra.";
            return false;
        }
        if (Fun.Aridade.ContainsKey(nova))
        {
            Status.Text = $"'{nova}' é nome de função e não pode ser usado como TAG.";
            return false;
        }
        if (linhas.Any(l => l != linha && Igual(l.Tag, nova)))
        {
            Status.Text = $"TAG repetida: '{nova}'.";
            return false;
        }
        Objetivo.Text = ManutencaoFormulas.RenomearTag(Objetivo.Text, antiga, nova);
        Restricoes.Text = ManutencaoFormulas.RenomearTag(Restricoes.Text, antiga, nova);
        Status.Text = $"TAG {antiga} renomeada para {nova} nas fórmulas.";
        return true;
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
        var novo = new Linha { Tag = "VAR" + k };
        Objetivo.Text = ManutencaoFormulas.AdicionarTermoNeutro(Objetivo.Text, novo.Tag);
        linhas.Add(novo);
        Status.Text = $"{novo.Tag} adicionada com o termo neutro 0*{novo.Tag} na função objetivo. Edite o coeficiente para definir a regra.";
    }
    void Remover_Click(object sender, RoutedEventArgs e)
    {
        Confirmar();
        var selecionadas = Grade.SelectedItems.OfType<Linha>().ToList();
        if (selecionadas.Count == 0) return;
        var mapa = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < linhas.Count; i++)
            if (linhas[i].Tag != "") mapa.TryAdd(linhas[i].Tag, i);
        var removidas = selecionadas.Select(l => l.Tag)
            .Where(t => t != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var r = ManutencaoFormulas.RemoverVariaveis(Objetivo.Text, Restricoes.Text, mapa, removidas);
        Objetivo.Text = r.Objetivo;
        Restricoes.Text = string.Join(Environment.NewLine, r.Restricoes);
        foreach (var l in selecionadas) linhas.Remove(l);
        Status.Text = r.Avisos.Count > 0
            ? string.Join(" ", r.Avisos)
            : removidas.Count == 0 ? "Itens removidos."
            : $"Removida(s) {removidas.Count} variável(is) e apagadas as referências nas fórmulas.";
    }

    void Carregar(Projeto p)
    {
        Confirmar();
        linhas.Clear();
        foreach (var l in p.Linhas) linhas.Add(l);
        Objetivo.Text = p.Objetivo; Restricoes.Text = p.Restricoes;
        Sentido.SelectedIndex = p.Sentido; Tipo.SelectedIndex = p.Tipo;
        Resultado.ItemsSource = null; Valor.Text = "—"; Situacao.Text = ""; Menor.Text = "Menor possível: —"; Maior.Text = "Maior possível: —";
        Explicacao.Text = "Informe os dados e clique em Calcular para ver a explicação.";
    }
    void Novo_Click(object sender, RoutedEventArgs e)
    {
        Carregar(new(new(), "", "", 0, 0));
        ModoAbas.SelectedIndex = 1;
    }
    void Exemplo_Click(object sender, RoutedEventArgs e)
    {
        Carregar(new(new()
        {
            new() { Tag = "VEL", Descricao = "Velocidade média", Unidade = "km/h", Minimo = 40, Maximo = 100 },
            new() { Tag = "NVIAG", Descricao = "Quantidade de viagens", Minimo = 1, Maximo = 20, Inteira = true }
        }, "NVIAG * (400*(0.15 + 0.00005*VEL^2)*6 + 400/VEL*150)", "NVIAG*28 >= 100", 0, 2));
        ModoAbas.SelectedIndex = 1;
    }

    void InicializarGuiado()
    {
        ModeloCombo.DisplayMemberPath = "Nome";
        ModeloCombo.ItemsSource = CatalogoModelos.Todos;
        ModeloCombo.SelectedIndex = 0;
    }

    void Modelo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ModeloCombo.SelectedItem is not IModeloNegocio modelo) return;
        modeloSelecionado = modelo;
        ModeloDescricao.Text = modelo.Descricao;
        ErroModelo.Text = "";
        FormulaGerada.Text = "";
        CamposModelo.Children.Clear();
        camposModelo.Clear();
        foreach (var campo in modelo.Campos)
        {
            var bloco = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            bloco.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(campo.Unidade) ? campo.Rotulo : $"{campo.Rotulo} ({campo.Unidade})",
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap
            });
            var caixa = new TextBox
            {
                Text = campo.ValorPadrao.ToString("0.###############", CultureInfo.InvariantCulture),
                Margin = new Thickness(0, 3, 0, 0),
                Tag = campo.Chave
            };
            camposModelo[campo.Chave] = caixa;
            bloco.Children.Add(caixa);
            if (!string.IsNullOrWhiteSpace(campo.Ajuda))
                bloco.Children.Add(new TextBlock
                {
                    Text = campo.Ajuda,
                    TextWrapping = TextWrapping.Wrap,
                    FontSize = 11,
                    Opacity = 0.7,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            CamposModelo.Children.Add(bloco);
        }
    }

    static bool TentarNumero(string texto, out double valor)
    {
        valor = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        var t = texto.Trim().Replace("R$", "").Replace("%", "").Replace(" ", "");
        if (t.Contains(','))
        {
            t = t.Replace(".", "").Replace(',', '.');
            return double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out valor) && double.IsFinite(valor);
        }
        return double.TryParse(t, NumberStyles.Float | NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out valor)
            && double.IsFinite(valor);
    }

    void CalcularModelo_Click(object sender, RoutedEventArgs e)
    {
        if (modeloSelecionado is not { } modelo) return;
        var entradas = new Dictionary<string, double>();
        foreach (var campo in modelo.Campos)
        {
            var caixa = camposModelo[campo.Chave];
            if (!TentarNumero(caixa.Text, out double valor))
            {
                ErroModelo.Text = $"Valor inválido em '{campo.Rotulo}'. Digite apenas números (ex.: 20 ou 20,5).";
                caixa.Focus();
                return;
            }
            entradas[campo.Chave] = valor;
        }

        ModeloGerado gerado;
        try { gerado = modelo.Gerar(entradas); }
        catch (ArgumentException ex) { ErroModelo.Text = ex.Message; return; }

        ErroModelo.Text = "";
        var texto = gerado.Objetivo;
        if (gerado.Restricoes.Count > 0) texto += Environment.NewLine + "Sujeito a: " + string.Join("; ", gerado.Restricoes);
        FormulaGerada.Text = texto;
        var linhasGeradas = gerado.Variaveis.Select(v => new Linha
        {
            Tag = v.Tag, Descricao = v.Descricao, Unidade = v.Unidade,
            Minimo = v.Minimo, Maximo = v.Maximo, Inteira = v.Inteira
        }).ToList();
        Carregar(new Projeto(linhasGeradas, gerado.Objetivo,
            string.Join(Environment.NewLine, gerado.Restricoes), (int)gerado.Sentido, (int)gerado.Tipo));
        modeloAtivo = modelo;
        entradasAtivas = entradas;
        geradoAtivo = gerado;
        Explicacao.Text = "Calculando com o modelo...";
        calculoGuiado = true;
        Rodar_Click(this, new RoutedEventArgs());
    }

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
        try
        {
            Carregar(JsonSerializer.Deserialize<Projeto>(File.ReadAllText(d.FileName))!);
            ModoAbas.SelectedIndex = 1;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message); }
    }
    void Parar_Click(object sender, RoutedEventArgs e) => cancelar?.Cancel();

    async void Rodar_Click(object sender, RoutedEventArgs e)
    {
        var usarExplicacaoGuiada = calculoGuiado;
        calculoGuiado = false;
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
            BtnRodar.IsEnabled = false; BtnParar.IsEnabled = true; BtnCalcularModelo.IsEnabled = false;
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
                Explicacao.Text = "Não foi possível explicar o resultado porque não há solução viável encontrada.";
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
                Explicacao.Text = usarExplicacaoGuiada && modeloAtivo != null && entradasAtivas != null && geradoAtivo != null
                    ? modeloAtivo.ExplicarResultado(entradasAtivas, geradoAtivo, m.X, m.F)
                    : "Resultado calculado pela otimização da função objetivo informada." + Environment.NewLine + Environment.NewLine + Objetivo.Text;
            }
            Status.Text = "Concluído";
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Verifique os dados"); }
        finally { BtnRodar.IsEnabled = true; BtnParar.IsEnabled = false; BtnCalcularModelo.IsEnabled = true; }
    }
}
