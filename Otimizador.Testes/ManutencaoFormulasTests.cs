using Otimizador.Expressoes;
using Xunit;

namespace Otimizador.Testes;

public class ManutencaoFormulasTests
{
    static Dictionary<string, int> Mapa(params string[] tags)
    {
        var mapa = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < tags.Length; i++) mapa[tags[i]] = i;
        return mapa;
    }

    const string ObjetivoFrete = "NVIAG * (400*(0.15 + 0.00005*VEL^2)*6 + 400/VEL*150)";
    const string RestricaoFrete = "NVIAG*28 >= 100";

    [Fact]
    public void RenomearTrocaSomenteTagInteira()
    {
        var texto = "vel + 1e2 + VEL_2 + max(VEL, 2) + sin(VEL)";
        Assert.Equal("SPEED + 1e2 + VEL_2 + max(SPEED, 2) + sin(SPEED)",
            ManutencaoFormulas.RenomearTag(texto, "VEL", "SPEED"));
    }

    [Fact]
    public void RenomearAtualizaObjetivoERestricoes()
    {
        var objetivo = ManutencaoFormulas.RenomearTag(ObjetivoFrete, "VEL", "VELOCIDADE");
        Assert.Equal("NVIAG * (400*(0.15 + 0.00005*VELOCIDADE^2)*6 + 400/VELOCIDADE*150)", objetivo);
        Assert.Equal("NVIAG*28 >= 100", ManutencaoFormulas.RenomearTag(RestricaoFrete, "VEL", "VELOCIDADE"));
    }

    [Fact]
    public void ExcluirVelRemoveSeusTermosDaFuncaoEMantemRestricaoSemVel()
    {
        var r = ManutencaoFormulas.RemoverVariaveis(ObjetivoFrete, RestricaoFrete,
            Mapa("VEL", "NVIAG"), new[] { "VEL" });
        Assert.Equal("NVIAG * 360", r.Objetivo);
        Assert.Equal(new[] { "NVIAG*28 >= 100" }, r.Restricoes);
        Assert.Empty(r.Avisos);
    }

    [Fact]
    public void ExcluirNviagMantemCustoPorViagemERemoveRestricaoQueDependiaDele()
    {
        var r = ManutencaoFormulas.RemoverVariaveis(ObjetivoFrete, RestricaoFrete,
            Mapa("VEL", "NVIAG"), new[] { "NVIAG" });
        Assert.Equal("400 * (0.15 + 0.00005 * VEL ^ 2) * 6 + 400 / VEL * 150", r.Objetivo);
        Assert.Empty(r.Restricoes);
        Assert.Single(r.Avisos);
        Assert.Contains("dependia", r.Avisos[0]);
    }

    [Fact]
    public void ExcluirVariavelRemoveSomenteOsTermosAditivosQueDependemDela()
    {
        var mapa = Mapa("A", "B", "C");
        var r = ManutencaoFormulas.RemoverVariaveis("A + B*C + sqrt(A) + ln(C)", "A + B >= C", mapa, new[] { "A" });
        Assert.Equal("B * C + ln(C)", r.Objetivo);
        Assert.Empty(r.Restricoes);
        Assert.Single(r.Avisos);

        var r2 = ManutencaoFormulas.RemoverVariaveis("A + B*C", "", mapa, new[] { "C" });
        Assert.Equal("A + B", r2.Objetivo);
    }

    [Fact]
    public void FatorDiretoExcluidoSaiDoProdutoSemApagarOsDemaisFatores()
    {
        var mapa = Mapa("A", "B", "C");
        Assert.Equal("B * C", ManutencaoFormulas.RemoverVariaveis("A * B * C", "", mapa, new[] { "A" }).Objetivo);
        Assert.Equal("A * B", ManutencaoFormulas.RemoverVariaveis("A * B * C", "", mapa, new[] { "C" }).Objetivo);
        Assert.Equal("A * C", ManutencaoFormulas.RemoverVariaveis("A * B * C", "", mapa, new[] { "B" }).Objetivo);
        Assert.Equal("", ManutencaoFormulas.RemoverVariaveis("A * B", "A + B >= 1", mapa, new[] { "A", "B" }).Objetivo);
    }

    [Fact]
    public void ExcluirVariavelEmFuncaoDivisorOuPotenciaRemoveOTermoInteiro()
    {
        var mapa = Mapa("A", "B");
        var r = ManutencaoFormulas.RemoverVariaveis("A + B/A + max(A, 2) + B^A", "B/A <= 1 + A", mapa, new[] { "A" });
        Assert.Equal("", r.Objetivo);
        Assert.Empty(r.Restricoes);
    }

    [Fact]
    public void FormulaSemVariavelExcluidaNaoEAfetada()
    {
        var objetivo = "B + 1";
        var restricao = "B >= 2";
        var r = ManutencaoFormulas.RemoverVariaveis(objetivo, restricao, Mapa("A", "B"), new[] { "A" });
        Assert.Equal(objetivo, r.Objetivo);
        Assert.Equal(new[] { restricao }, r.Restricoes);
        Assert.Empty(r.Avisos);
    }

    [Fact]
    public void FormulaInvalidaComTagExcluidaEClassificadaERemovidaComAviso()
    {
        var r = ManutencaoFormulas.RemoverVariaveis("A + ", "A +  >= 3", Mapa("A"), new[] { "A" });
        Assert.Equal("", r.Objetivo);
        Assert.Empty(r.Restricoes);
        Assert.Equal(2, r.Avisos.Count);
    }

    [Fact]
    public void AdicionarTermoNeutroCriaOuAcrescentaTermoDeCoeficienteZero()
    {
        Assert.Equal("0*VAR1", ManutencaoFormulas.AdicionarTermoNeutro("", "VAR1"));
        Assert.Equal("X + 2 + 0*VAR2", ManutencaoFormulas.AdicionarTermoNeutro("X + 2", "VAR2"));
        Assert.Equal("X + 2", ManutencaoFormulas.AdicionarTermoNeutro("X + 2", "x"));
        Assert.Throws<FormatException>(() => ManutencaoFormulas.AdicionarTermoNeutro("X", "1VAR"));
    }

    [Fact]
    public void TermoNeutroNaoAlteraOValorDaFuncao()
    {
        var tags = new TabelaTags();
        tags.Adicionar("X", new Var(0));
        tags.Adicionar("VAR2", new Var(1));
        var f = Parser.Analisar("X * 2 + 0*VAR2", tags);
        Assert.Equal(6, f.Avaliar(new[] { 3.0, 1000.0 }), 12);
    }

    [Fact]
    public void ExcluirVariavelQueEntrouComoTermoNeutroDevolveFormulaOriginalValida()
    {
        var mapa = Mapa("VEL", "NVIAG", "VAR3");
        var comNeutro = ManutencaoFormulas.AdicionarTermoNeutro(ObjetivoFrete, "VAR3");
        var r = ManutencaoFormulas.RemoverVariaveis(comNeutro, RestricaoFrete, mapa, new[] { "VAR3" });
        Assert.Equal("NVIAG * (400 * (0.15 + 0.00005 * VEL ^ 2) * 6 + 400 / VEL * 150)", r.Objetivo);
        Assert.Equal(new[] { "NVIAG*28 >= 100" }, r.Restricoes);
        Assert.DoesNotContain("VAR3", r.Objetivo);

        var tags = new TabelaTags();
        tags.Adicionar("VEL", new Var(0));
        tags.Adicionar("NVIAG", new Var(1));
        var original = Parser.Analisar(ObjetivoFrete, tags);
        var depois = Parser.Analisar(r.Objetivo, tags);
        Assert.Equal(original.Avaliar(new[] { 63.0, 4.0 }), depois.Avaliar(new[] { 63.0, 4.0 }), 10);
    }
}
