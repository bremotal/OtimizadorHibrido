using System.Text;
using Otimizador.Core;

namespace Otimizador.Modelos;

// Dois produtos disputam horas de máquina e horas de trabalho. Decide quanto produzir de cada um.
public sealed class ModeloMixProducao : IModeloNegocio
{
    public string Id => "mix-producao";
    public string Nome => "Mix de produção (dois produtos)";
    public string Categoria => "Produção e recursos";
    public string Descricao => "Define quanto produzir de dois produtos para maximizar a margem de contribuição, respeitando horas de máquina, horas de trabalho e a demanda máxima de cada produto. As quantidades são inteiras.";

    public IReadOnlyList<CampoModelo> Campos { get; } = new CampoModelo[]
    {
        new("MargemA", "Margem de contribuição do produto A", "R$/un", "Preço de venda menos custos variáveis de uma unidade de A.", 40),
        new("MargemB", "Margem de contribuição do produto B", "R$/un", "Preço de venda menos custos variáveis de uma unidade de B.", 30),
        new("HorasMaquinaA", "Horas de máquina por unidade de A", "h/un", "Tempo de máquina necessário para cada unidade de A.", 2),
        new("HorasMaquinaB", "Horas de máquina por unidade de B", "h/un", "Tempo de máquina necessário para cada unidade de B.", 1),
        new("HorasMaquinaDisponiveis", "Horas de máquina disponíveis", "h", "Capacidade total de máquina no período.", 100),
        new("HorasTrabalhoA", "Horas de trabalho por unidade de A", "h/un", "Mão de obra necessária para cada unidade de A.", 1),
        new("HorasTrabalhoB", "Horas de trabalho por unidade de B", "h/un", "Mão de obra necessária para cada unidade de B.", 2),
        new("HorasTrabalhoDisponiveis", "Horas de trabalho disponíveis", "h", "Capacidade total de mão de obra no período.", 120),
        new("DemandaMaximaA", "Demanda máxima do produto A", "un", "Máximo de unidades de A que o mercado compra (inteiro).", 60),
        new("DemandaMaximaB", "Demanda máxima do produto B", "un", "Máximo de unidades de B que o mercado compra (inteiro).", 80)
    };

    public ModeloGerado Gerar(IReadOnlyDictionary<string, double> v)
    {
        double ma = Formato.Ler(v, "MargemA", "Margem de contribuição do produto A");
        double mb = Formato.Ler(v, "MargemB", "Margem de contribuição do produto B");
        double hma = Formato.Ler(v, "HorasMaquinaA", "Horas de máquina por unidade de A");
        double hmb = Formato.Ler(v, "HorasMaquinaB", "Horas de máquina por unidade de B");
        double hmd = Formato.Ler(v, "HorasMaquinaDisponiveis", "Horas de máquina disponíveis");
        double hta = Formato.Ler(v, "HorasTrabalhoA", "Horas de trabalho por unidade de A");
        double htb = Formato.Ler(v, "HorasTrabalhoB", "Horas de trabalho por unidade de B");
        double htd = Formato.Ler(v, "HorasTrabalhoDisponiveis", "Horas de trabalho disponíveis");
        double maxA = Formato.Ler(v, "DemandaMaximaA", "Demanda máxima do produto A");
        double maxB = Formato.Ler(v, "DemandaMaximaB", "Demanda máxima do produto B");

        Formato.Exigir(ma >= 0 && mb >= 0, "As margens de contribuição não podem ser negativas.");
        Formato.Exigir(hma >= 0 && hmb >= 0 && hta >= 0 && htb >= 0, "As horas por unidade não podem ser negativas.");
        Formato.Exigir(hmd >= 0 && htd >= 0, "As horas disponíveis não podem ser negativas.");
        Formato.Exigir(maxA >= 1 && Math.Abs(maxA - Math.Round(maxA)) < 1e-9, "A demanda máxima de A deve ser um número inteiro maior ou igual a 1.");
        Formato.Exigir(maxB >= 1 && Math.Abs(maxB - Math.Round(maxB)) < 1e-9, "A demanda máxima de B deve ser um número inteiro maior ou igual a 1.");

        string n(double valor) => Formato.N(valor);
        string objetivo = $"{n(ma)} * QTD_A + {n(mb)} * QTD_B";
        var restricoes = new[]
        {
            $"{n(hma)} * QTD_A + {n(hmb)} * QTD_B <= {n(hmd)}",
            $"{n(hta)} * QTD_A + {n(htb)} * QTD_B <= {n(htd)}"
        };
        var variaveis = new List<Variavel>
        {
            new("QTD_A", "Quantidade do produto A", "un", 0, Math.Round(maxA), true),
            new("QTD_B", "Quantidade do produto B", "un", 0, Math.Round(maxB), true)
        };
        return new(Id, Nome, Descricao, TipoProjeto.Inteiras, SentidoOtimizacao.Maximizar, variaveis, objetivo, restricoes);
    }

    public string ExplicarResultado(IReadOnlyDictionary<string, double> v, ModeloGerado modelo, double[] x, double valorObjetivo)
    {
        double ma = v["MargemA"], mb = v["MargemB"], hma = v["HorasMaquinaA"], hmb = v["HorasMaquinaB"], hmd = v["HorasMaquinaDisponiveis"];
        double hta = v["HorasTrabalhoA"], htb = v["HorasTrabalhoB"], htd = v["HorasTrabalhoDisponiveis"];
        int a = (int)Math.Round(x[0]), b = (int)Math.Round(x[1]);
        double usoMaquina = hma * a + hmb * b;
        double usoTrabalho = hta * a + htb * b;
        var sb = new StringBuilder();
        sb.AppendLine($"Mix sugerido: {a} unidades do produto A e {b} unidades do produto B");
        sb.AppendLine($"Horas de máquina usadas: {Formato.Numero(usoMaquina, "N1")} de {Formato.Numero(hmd, "N1")} h");
        sb.AppendLine($"Horas de trabalho usadas: {Formato.Numero(usoTrabalho, "N1")} de {Formato.Numero(htd, "N1")} h");
        sb.AppendLine();
        sb.AppendLine("Como a conta foi montada:");
        sb.AppendLine("Resultado = margem de A × quantidade de A + margem de B × quantidade de B");
        sb.AppendLine($"Resultado = R$ {Formato.Moeda(ma)} × {a} + R$ {Formato.Moeda(mb)} × {b}");
        sb.Append($"Margem total máxima = R$ {Formato.Moeda(valorObjetivo)}");
        return sb.ToString();
    }
}
