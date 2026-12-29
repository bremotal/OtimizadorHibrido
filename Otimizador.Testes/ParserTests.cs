using Otimizador.Expressoes;
using Xunit;

namespace Otimizador.Testes;

public class ParserTests
{
    static TabelaTags Tags(params string[] nomes)
    {
        var t = new TabelaTags();
        for (int i = 0; i < nomes.Length; i++) t.Adicionar(nomes[i], new Var(i));
        return t;
    }

    [Fact]
    public void PrecedenciaEAssociatividadeSaoRespeitadas()
    {
        var t = Tags("X", "Y");
        Assert.Equal(512, Parser.Analisar("2^3^2", t).Avaliar(new[] { 0.0, 0.0 }), 12);
        Assert.Equal(-9, Parser.Analisar("-X^2", t).Avaliar(new[] { 3.0, 0.0 }), 12);
        Assert.Equal(0.5, Parser.Analisar("1/2", t).Avaliar(new[] { 0.0, 0.0 }), 12);
        Assert.Equal(14, Parser.Analisar("2 + 3 * 4", t).Avaliar(new[] { 0.0, 0.0 }), 12);
        Assert.Equal(20, Parser.Analisar("(2 + 3) * 4", t).Avaliar(new[] { 0.0, 0.0 }), 12);
    }

    [Fact]
    public void FuncoesMatematicasSaoAvaliadas()
    {
        var t = Tags();
        const string formula = "sqrt(9) + abs(-2) + min(4,2) + max(1,5) + ln(exp(1)) + log10(100) + sin(0) + cos(0)";
        Assert.Equal(16, Parser.Analisar(formula, t).Avaliar(Array.Empty<double>()), 12);
    }

    [Fact]
    public void TagEDiferenteDeCaixa()
    {
        var t = Tags("VEL");
        Assert.Equal(42, Parser.Analisar("vel + VEL - VEL", t).Avaliar(new[] { 42.0 }), 12);
    }

    [Fact]
    public void RestricoesSaoConvertidasParaMenorOuIgualAZero()
    {
        var t = Tags("X");
        var maiorIgual = Parser.Restricao("2*X >= 4", t);
        Assert.True(maiorIgual.Avaliar(new[] { 3.0 }) < 0);
        Assert.Equal(0, maiorIgual.Avaliar(new[] { 2.0 }), 12);
        Assert.True(maiorIgual.Avaliar(new[] { 1.0 }) > 0);

        var igual = Parser.Restricao("X = 2", t);
        Assert.True(igual.Avaliar(new[] { 2.0 }) <= 0);
        Assert.True(igual.Avaliar(new[] { 2.1 }) > 0);
    }

    [Fact]
    public void ErrosIndicamTagOuPosicao()
    {
        var t = Tags("X");
        var semTag = Assert.Throws<FormatException>(() => Parser.Analisar("NVIAG*28 >= 100", t));
        Assert.Contains("TAG desconhecida: 'NVIAG'", semTag.Message);

        var sintaxe = Assert.Throws<FormatException>(() => Parser.Analisar("X + ", t));
        Assert.Contains("posição", sintaxe.Message);

        var restricao = Assert.Throws<FormatException>(() => Parser.Restricao("X + 1", t));
        Assert.Contains("Restrição precisa", restricao.Message);
    }

    [Fact]
    public void TabelaDeTagsRejeitaTagInvalidaRepetidaOuNomeDeFuncao()
    {
        var t = new TabelaTags();
        Assert.Throws<FormatException>(() => t.Adicionar("1FIT", new Var(0)));
        Assert.Throws<FormatException>(() => t.Adicionar("sin", new Var(0)));
        t.Adicionar("FIT", new Var(0));
        Assert.Throws<FormatException>(() => t.Adicionar("fit", new Var(1)));
    }
}
