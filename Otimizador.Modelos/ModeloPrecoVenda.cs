using System.Text;
using Otimizador.Core;

namespace Otimizador.Modelos;

// Lucro = (preço - custo variável) × (demanda base - sensibilidade × preço) - custo fixo.
public sealed class ModeloPrecoVenda : IModeloNegocio
{
    public string Id => "preco-venda";
    public string Nome => "Preço ideal de venda";
    public string Categoria => "Preço e lucro";
    public string Descricao => "Encontra o preço que maximiza o lucro. Considera custo variável, custo fixo e uma demanda que diminui conforme o preço sobe (relação linear).";

    public IReadOnlyList<CampoModelo> Campos { get; } = new CampoModelo[]
    {
        new("CustoUnitario", "Custo variável por unidade", "R$/unidade", "Quanto custa produzir ou comprar cada unidade vendida.", 20),
        new("CustoFixo", "Custo fixo total", "R$", "Aluguel, salários e outros custos que existem mesmo sem vender nada.", 2000),
        new("DemandaBase", "Demanda base", "unidades", "Quantidade estimada vendida se o preço fosse zero na relação linear.", 1000),
        new("Sensibilidade", "Sensibilidade da demanda ao preço", "unidades por R$", "Quantas unidades deixam de ser vendidas a cada R$ 1,00 de aumento no preço.", 8),
        new("PrecoMinimo", "Menor preço a considerar", "R$/unidade", "Limite inferior para o preço de venda.", 20),
        new("PrecoMaximo", "Maior preço a considerar", "R$/unidade", "Limite superior para o preço de venda.", 100)
    };

    public ModeloGerado Gerar(IReadOnlyDictionary<string, double> v)
    {
        double custo = Formato.Ler(v, "CustoUnitario", "Custo variável por unidade");
        double fixo = Formato.Ler(v, "CustoFixo", "Custo fixo total");
        double demanda = Formato.Ler(v, "DemandaBase", "Demanda base");
        double sens = Formato.Ler(v, "Sensibilidade", "Sensibilidade da demanda ao preço");
        double pMin = Formato.Ler(v, "PrecoMinimo", "Menor preço a considerar");
        double pMax = Formato.Ler(v, "PrecoMaximo", "Maior preço a considerar");

        Formato.Exigir(custo >= 0, "O custo variável por unidade não pode ser negativo.");
        Formato.Exigir(fixo >= 0, "O custo fixo total não pode ser negativo.");
        Formato.Exigir(demanda > 0, "A demanda base deve ser maior que zero.");
        Formato.Exigir(sens > 0, "A sensibilidade da demanda ao preço deve ser maior que zero.");
        Formato.Exigir(pMin >= 0, "O menor preço não pode ser negativo.");
        Formato.Exigir(pMax > pMin, "O maior preço deve ser maior que o menor preço.");
        Formato.Exigir(demanda - sens * pMax >= 0,
            "Com esse preço máximo e essa sensibilidade, a demanda estimada ficaria negativa. Reduza o preço máximo ou a sensibilidade.");

        string f = Formato.N(custo), b = Formato.N(demanda), s = Formato.N(sens), cf = Formato.N(fixo);
        string objetivo = $"(PRECO - {f}) * ({b} - {s} * PRECO) - {cf}";
        var variaveis = new List<Variavel>
        {
            new("PRECO", "Preço de venda", "R$/un", pMin, pMax, false)
        };
        return new(Id, Nome, Descricao, TipoProjeto.Reais, SentidoOtimizacao.Maximizar, variaveis, objetivo, Array.Empty<string>());
    }

    public string ExplicarResultado(IReadOnlyDictionary<string, double> v, ModeloGerado modelo, double[] x, double valorObjetivo)
    {
        double custo = v["CustoUnitario"], fixo = v["CustoFixo"], baseDemanda = v["DemandaBase"], sens = v["Sensibilidade"];
        double preco = x[0];
        double quantidade = Math.Max(0, baseDemanda - sens * preco);
        double margem = preco - custo;
        var sb = new StringBuilder();
        sb.AppendLine($"Preço sugerido: R$ {Formato.Moeda(preco)}");
        sb.AppendLine($"Quantidade estimada de vendas: {Formato.Numero(quantidade)} unidades");
        sb.AppendLine($"Lucro por unidade: R$ {Formato.Moeda(margem)}");
        sb.AppendLine();
        sb.AppendLine("Como a conta foi montada:");
        sb.AppendLine("Lucro = (preço − custo variável) × quantidade estimada − custo fixo");
        sb.AppendLine($"Lucro = ({Formato.Moeda(preco)} − {Formato.Moeda(custo)}) × {Formato.Numero(quantidade)} − {Formato.Moeda(fixo)}");
        sb.Append($"Lucro máximo estimado = R$ {Formato.Moeda(valorObjetivo)}");
        return sb.ToString();
    }
}
