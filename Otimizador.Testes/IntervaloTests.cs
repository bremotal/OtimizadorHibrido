using Otimizador.Expressoes;
using Xunit;

namespace Otimizador.Testes;

public class IntervaloTests
{
    [Fact]
    public void IntervaloArredondaParaFora()
    {
        var i = Intervalo.De(0.1, 0.2);
        Assert.True(i.L < 0.1);
        Assert.True(i.H > 0.2);
    }

    [Fact]
    public void PotenciaParSobreIntervaloQueCruzaZeroUsaMenorZero()
    {
        var t = new TabelaTags();
        t.Adicionar("X", new Var(0));
        var f = Parser.Analisar("X^2", t);
        var r = AvaliadorIntervalar.Avaliar(f, new[] { Intervalo.De(-2, 1) });
        Assert.True(r.L <= 0 && r.L > -1e-9);
        Assert.True(r.H >= 4 && r.H < 4.000001);
    }

    [Fact]
    public void DivisaoPorIntervaloQueContemZeroFicaConservadora()
    {
        var t = new TabelaTags();
        t.Adicionar("X", new Var(0));
        var f = Parser.Analisar("1/X", t);
        var r = AvaliadorIntervalar.Avaliar(f, new[] { Intervalo.De(-1, 1) });
        Assert.True(double.IsNegativeInfinity(r.L));
        Assert.True(double.IsPositiveInfinity(r.H));
    }

    [Fact]
    public void FuncoesMonotonasPreservamOsLimites()
    {
        var t = new TabelaTags();
        t.Adicionar("X", new Var(0));
        var f = Parser.Analisar("sqrt(X)", t);
        var r = AvaliadorIntervalar.Avaliar(f, new[] { Intervalo.De(4, 9) });
        Assert.True(r.L <= 2);
        Assert.True(r.H >= 3);
    }
}
