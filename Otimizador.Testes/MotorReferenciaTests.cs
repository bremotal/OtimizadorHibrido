using Otimizador.Core;
using Otimizador.Expressoes;
using Otimizador.Motor;
using Xunit;

namespace Otimizador.Testes;

public class MotorReferenciaTests
{
    sealed class SemProgresso : IProgress<string> { public void Report(string value) { } }

    static Solucao Resolver(ProblemaOtimizacao p, double segundos = 3)
        => MotorGlobal.Resolver(p, segundos, new SemProgresso(), CancellationToken.None);

    [Fact]
    public void T01_RosenbrockEncontraUm()
    {
        var tags = new TabelaTags();
        tags.Adicionar("X", new Var(0));
        tags.Adicionar("Y", new Var(1));
        var objetivo = Parser.Analisar("(1-X)^2 + 100*(Y-X^2)^2", tags);
        var p = new ProblemaOtimizacao("Rosenbrock", SentidoOtimizacao.Minimizar, new[]
        {
            new VariavelDecisao("X", 0, -2, 2),
            new VariavelDecisao("Y", 0, -2, 2)
        }, objetivo.Avaliar, new List<Func<double[], double>>());

        var sol = Resolver(p);
        Assert.True(sol.Viol <= 1e-3);
        Assert.True(sol.F < 1e-4, $"F={sol.F}");
        Assert.Equal(1.0, sol.X[0], 3);
        Assert.Equal(1.0, sol.X[1], 3);
    }

    [Fact]
    public void T03_SelaAtingeMenosUmNaFronteira()
    {
        var tags = new TabelaTags();
        tags.Adicionar("X", new Var(0));
        tags.Adicionar("Y", new Var(1));
        var objetivo = Parser.Analisar("X^2 - Y^2", tags);
        var p = new ProblemaOtimizacao("Sela", SentidoOtimizacao.Minimizar, new[]
        {
            new VariavelDecisao("X", 0, -1, 1),
            new VariavelDecisao("Y", 0, -1, 1)
        }, objetivo.Avaliar, new List<Func<double[], double>>());

        var sol = Resolver(p);
        Assert.True(sol.Viol <= 1e-3);
        Assert.InRange(sol.F, -1.000001, -0.999);
        Assert.InRange(Math.Abs(sol.X[0]), 0, 0.02);
        Assert.True(Math.Abs(sol.X[1]) > 0.999);
    }

    [Fact]
    public void T02_RastriginCincoVariaveisAtingeAOrigem()
    {
        var tags = new TabelaTags();
        var nomes = new[] { "X1", "X2", "X3", "X4", "X5" };
        for (int i = 0; i < nomes.Length; i++) tags.Adicionar(nomes[i], new Var(i));
        const string pi = "3.14159265358979323846";
        var objetivo = Parser.Analisar(
            $"50 + X1^2 + X2^2 + X3^2 + X4^2 + X5^2 - 10*(cos(2*{pi}*X1) + cos(2*{pi}*X2) + cos(2*{pi}*X3) + cos(2*{pi}*X4) + cos(2*{pi}*X5))", tags);
        var p = new ProblemaOtimizacao("Rastrigin 5D", SentidoOtimizacao.Minimizar,
            nomes.Select(n => new VariavelDecisao(n, 0, -5.12, 5.12)).ToList(),
            objetivo.Avaliar, new List<Func<double[], double>>());

        var sol = Resolver(p, 5);
        Assert.True(sol.Viol <= 1e-3);
        Assert.True(sol.F < 1e-4, $"F={sol.F}");
        Assert.All(sol.X, v => Assert.InRange(Math.Abs(v), 0, 1e-2));
    }

    [Fact]
    public void T04_FreteMistoEncontraVelocidadeENumeroDeViagens()
    {
        var tags = new TabelaTags();
        tags.Adicionar("VEL", new Var(0));
        tags.Adicionar("NVIAG", new Var(1));
        var objetivo = Parser.Analisar("NVIAG * (400*(0.15 + 0.00005*VEL^2)*6 + 400/VEL*150)", tags);
        var restricao = Parser.Restricao("NVIAG*28 >= 100", tags);
        var p = new ProblemaOtimizacao("Frete", SentidoOtimizacao.Minimizar, new[]
        {
            new VariavelDecisao("VEL", 63, 40, 100),
            new VariavelDecisao("NVIAG", 4, 1, 20, EhInteira: true)
        }, objetivo.Avaliar, new List<Func<double[], double>> { restricao.Avaliar });

        var sol = Resolver(p);
        Assert.True(sol.Viol <= 1e-3);
        Assert.InRange(sol.F, 7154.5, 7154.8);
        Assert.InRange(sol.X[0], 62.5, 63.5);
        Assert.Equal(4, (int)Math.Round(sol.X[1]));
    }
}
