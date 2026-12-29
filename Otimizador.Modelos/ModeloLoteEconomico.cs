using System.Text;
using Otimizador.Core;

namespace Otimizador.Modelos;

// Lote econômico de compra: equilibra custo de pedir e custo de estocar.
public sealed class ModeloLoteEconomico : IModeloNegocio
{
    public string Id => "lote-economico";
    public string Nome => "Lote econômico de compra (EOQ)";
    public string Categoria => "Estoque e compras";
    public string Descricao => "Descobre o tamanho de pedido que minimiza a soma do custo de fazer pedidos com o custo de manter estoque ao longo do ano.";

    public IReadOnlyList<CampoModelo> Campos { get; } = new CampoModelo[]
    {
        new("DemandaAnual", "Demanda anual do item", "unidades/ano", "Quantidade total consumida ou vendida no ano.", 12000),
        new("CustoPedido", "Custo de cada pedido", "R$/pedido", "Quanto custa emitir, receber e conferir um pedido.", 150),
        new("CustoArmazenagem", "Custo de manter uma unidade em estoque", "R$/unidade/ano", "Espaço, seguro, capital parado e perdas por unidade ao ano.", 4),
        new("LoteMinimo", "Menor lote de compra", "unidades", "Quantidade mínima que o fornecedor aceita vender.", 1),
        new("LoteMaximo", "Maior lote de compra", "unidades", "Capacidade máxima de armazenagem ou de compra por pedido.", 12000)
    };

    public ModeloGerado Gerar(IReadOnlyDictionary<string, double> v)
    {
        double demanda = Formato.Ler(v, "DemandaAnual", "Demanda anual do item");
        double custoPedido = Formato.Ler(v, "CustoPedido", "Custo de cada pedido");
        double custoEstoque = Formato.Ler(v, "CustoArmazenagem", "Custo de manter uma unidade em estoque");
        double loteMin = Formato.Ler(v, "LoteMinimo", "Menor lote de compra");
        double loteMax = Formato.Ler(v, "LoteMaximo", "Maior lote de compra");

        Formato.Exigir(demanda > 0, "A demanda anual deve ser maior que zero.");
        Formato.Exigir(custoPedido > 0, "O custo de cada pedido deve ser maior que zero.");
        Formato.Exigir(custoEstoque > 0, "O custo de armazenagem deve ser maior que zero.");
        Formato.Exigir(loteMin > 0, "O menor lote de compra deve ser maior que zero.");
        Formato.Exigir(loteMax > loteMin, "O maior lote de compra deve ser maior que o menor lote.");

        string n(double valor) => Formato.N(valor);
        string objetivo = $"({n(demanda)} * {n(custoPedido)}) / LOTE + ({n(custoEstoque)} * LOTE) / 2";
        var variaveis = new List<Variavel>
        {
            new("LOTE", "Tamanho do lote de compra", "un", loteMin, loteMax, false)
        };
        return new(Id, Nome, Descricao, TipoProjeto.Reais, SentidoOtimizacao.Minimizar, variaveis, objetivo, Array.Empty<string>());
    }

    public string ExplicarResultado(IReadOnlyDictionary<string, double> v, ModeloGerado modelo, double[] x, double valorObjetivo)
    {
        double demanda = v["DemandaAnual"], custoPedido = v["CustoPedido"], custoEstoque = v["CustoArmazenagem"];
        double lote = x[0];
        double pedidosPorAno = demanda / lote;
        double custoPedidos = demanda * custoPedido / lote;
        double custoEstoqueTotal = custoEstoque * lote / 2;
        var sb = new StringBuilder();
        sb.AppendLine($"Lote de compra sugerido: {Formato.Numero(lote, "N1")} unidades por pedido");
        sb.AppendLine($"Quantidade de pedidos por ano: {Formato.Numero(pedidosPorAno, "N1")}");
        sb.AppendLine($"Custo anual com pedidos: R$ {Formato.Moeda(custoPedidos)}");
        sb.AppendLine($"Custo anual de estoque: R$ {Formato.Moeda(custoEstoqueTotal)}");
        sb.AppendLine();
        sb.AppendLine("Como a conta foi montada:");
        sb.AppendLine("Custo total = (demanda anual ÷ lote) × custo do pedido + (lote ÷ 2) × custo de estoque por unidade");
        sb.Append($"Custo total mínimo = R$ {Formato.Moeda(valorObjetivo)} por ano");
        return sb.ToString();
    }
}
