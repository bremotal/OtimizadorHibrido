using System.Globalization;
using Otimizador.Core;

namespace Otimizador.Modelos;

// Campo que o usuário leigo preenche. O modelo usa esses valores para montar as fórmulas.
public record CampoModelo(string Chave, string Rotulo, string Unidade, string Ajuda, double ValorPadrao);

// Resultado da montagem: já contém variáveis, objetivo, restrições e tipo, prontos para o motor.
public record ModeloGerado(
    string Id, string Nome, string Descricao, TipoProjeto Tipo, SentidoOtimizacao Sentido,
    IReadOnlyList<Variavel> Variaveis, string Objetivo, IReadOnlyList<string> Restricoes);

public interface IModeloNegocio
{
    string Id { get; }
    string Nome { get; }
    string Categoria { get; }
    string Descricao { get; }
    IReadOnlyList<CampoModelo> Campos { get; }

    // Valida os dados do negócio e devolve o problema pronto para otimizar.
    ModeloGerado Gerar(IReadOnlyDictionary<string, double> valores);

    // Traduz o resultado em linguagem simples, com os números do próprio usuário.
    string ExplicarResultado(IReadOnlyDictionary<string, double> valores, ModeloGerado modelo,
        double[] valoresEncontrados, double valorObjetivo);
}

public static class CatalogoModelos
{
    public static IReadOnlyList<IModeloNegocio> Todos { get; } = new IModeloNegocio[]
    {
        new ModeloPrecoVenda(),
        new ModeloFrete(),
        new ModeloLoteEconomico(),
        new ModeloMixProducao(),
        new ModeloMisturaIngredientes()
    };
}

internal static class Formato
{
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    // Número em formato aceito pelo parser: sem notação científica para valores usuais.
    public static string N(double v)
    {
        if (v == 0) return "0";
        double abs = Math.Abs(v);
        return abs >= 1e-9 && abs < 1e12
            ? v.ToString("0.###############", Inv)
            : v.ToString("R", Inv);
    }

    public static string Moeda(double v) => v.ToString("N2", Br);
    public static string Numero(double v, string formato = "N2") => v.ToString(formato, Br);

    public static double Ler(IReadOnlyDictionary<string, double> valores, string chave, string rotulo)
    {
        if (!valores.TryGetValue(chave, out double v) || !double.IsFinite(v))
            throw new ArgumentException($"Informe um número válido para '{rotulo}'.");
        return v;
    }

    public static void Exigir(bool condicao, string mensagem)
    {
        if (!condicao) throw new ArgumentException(mensagem);
    }
}
