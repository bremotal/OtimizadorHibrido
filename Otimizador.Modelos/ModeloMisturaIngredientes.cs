using System.Text;
using Otimizador.Core;

namespace Otimizador.Modelos;

// Mistura de dois ingredientes: atende quantidade e teor mínimo de proteína com o menor custo.
public sealed class ModeloMisturaIngredientes : IModeloNegocio
{
    public string Id => "mistura-ingredientes";
    public string Nome => "Mistura de dois ingredientes (mínimo custo)";
    public string Categoria => "Mistura e formulação";
    public string Descricao => "Calcula quanto usar de dois ingredientes para atingir uma quantidade total e um teor mínimo de proteína (ou outro nutriente) pelo menor custo possível.";

    public IReadOnlyList<CampoModelo> Campos { get; } = new CampoModelo[]
    {
        new("QtdTotal", "Quantidade total da mistura", "kg", "Quanto produto final precisa ser produzido.", 1000),
        new("ProteinaMin", "Teor mínimo de proteína desejado", "%", "Percentual mínimo de proteína na mistura final (ex.: 20).", 20),
        new("Proteina1", "Teor de proteína do ingrediente 1", "%", "Percentual do nutriente no ingrediente 1 (ex.: milho com 9%).", 9),
        new("Proteina2", "Teor de proteína do ingrediente 2", "%", "Percentual do nutriente no ingrediente 2 (ex.: farelo de soja com 45%).", 45),
        new("Custo1", "Custo do ingrediente 1", "R$/kg", "Preço por quilo do ingrediente 1.", 2.20),
        new("Custo2", "Custo do ingrediente 2", "R$/kg", "Preço por quilo do ingrediente 2.", 3.50)
    };

    public ModeloGerado Gerar(IReadOnlyDictionary<string, double> v)
    {
        double total = Formato.Ler(v, "QtdTotal", "Quantidade total da mistura");
        double pMin = Formato.Ler(v, "ProteinaMin", "Teor mínimo de proteína desejado");
        double p1 = Formato.Ler(v, "Proteina1", "Teor de proteína do ingrediente 1");
        double p2 = Formato.Ler(v, "Proteina2", "Teor de proteína do ingrediente 2");
        double c1 = Formato.Ler(v, "Custo1", "Custo do ingrediente 1");
        double c2 = Formato.Ler(v, "Custo2", "Custo do ingrediente 2");

        Formato.Exigir(total > 0, "A quantidade total da mistura deve ser maior que zero.");
        Formato.Exigir(pMin >= 0 && pMin <= 100, "O teor mínimo de proteína deve estar entre 0 e 100%.");
        Formato.Exigir(p1 >= 0 && p1 <= 100 && p2 >= 0 && p2 <= 100, "Os teores de proteína dos ingredientes devem estar entre 0 e 100%.");
        Formato.Exigir(c1 >= 0 && c2 >= 0, "Os custos dos ingredientes não podem ser negativos.");
        Formato.Exigir(Math.Max(p1, p2) >= pMin,
            "Os ingredientes disponíveis não atingem o teor mínimo de proteína desejado. Aumente o teor de algum ingrediente ou reduza a exigência.");

        string n(double valor) => Formato.N(valor);
        string objetivo = $"{n(c1)} * QTD_1 + {n(c2)} * QTD_2";
        var restricoes = new[]
        {
            $"QTD_1 + QTD_2 >= {n(total)}",
            $"{n(p1)} * QTD_1 + {n(p2)} * QTD_2 >= {n(pMin * total)}"
        };
        var variaveis = new List<Variavel>
        {
            new("QTD_1", "Quantidade do ingrediente 1", "kg", 0, total, false),
            new("QTD_2", "Quantidade do ingrediente 2", "kg", 0, total, false)
        };
        return new(Id, Nome, Descricao, TipoProjeto.Reais, SentidoOtimizacao.Minimizar, variaveis, objetivo, restricoes);
    }

    public string ExplicarResultado(IReadOnlyDictionary<string, double> v, ModeloGerado modelo, double[] x, double valorObjetivo)
    {
        double total = v["QtdTotal"], pMin = v["ProteinaMin"], p1 = v["Proteina1"], p2 = v["Proteina2"], c1 = v["Custo1"], c2 = v["Custo2"];
        double q1 = x[0], q2 = x[1];
        double mistura = q1 + q2;
        double proteinaKg = (p1 * q1 + p2 * q2) / 100;
        double exigenciaKg = pMin * total / 100;
        var sb = new StringBuilder();
        sb.AppendLine($"Ingrediente 1: {Formato.Numero(q1, "N1")} kg");
        sb.AppendLine($"Ingrediente 2: {Formato.Numero(q2, "N1")} kg");
        sb.AppendLine($"Mistura total: {Formato.Numero(mistura, "N1")} kg (necessário: {Formato.Numero(total, "N1")} kg)");
        sb.AppendLine($"Proteína fornecida: {Formato.Numero(proteinaKg, "N1")} kg (mínimo exigido: {Formato.Numero(exigenciaKg, "N1")} kg)");
        sb.AppendLine();
        sb.AppendLine("Como a conta foi montada:");
        sb.AppendLine("Custo total = custo do ingrediente 1 × quantidade 1 + custo do ingrediente 2 × quantidade 2");
        sb.AppendLine($"Custo total = R$ {Formato.Moeda(c1)} × {Formato.Numero(q1, "N1")} kg + R$ {Formato.Moeda(c2)} × {Formato.Numero(q2, "N1")} kg");
        sb.Append($"Custo mínimo = R$ {Formato.Moeda(valorObjetivo)}");
        return sb.ToString();
    }
}
