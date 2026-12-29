using Otimizador.Core;
using Otimizador.Expressoes;
using Otimizador.Modelos;
using Otimizador.Motor;
using Xunit;

namespace Otimizador.Testes;

public class ModelosTests
{
    sealed class SemProgresso : IProgress<string> { public void Report(string value) { } }

    static IModeloNegocio Modelo(string id) => CatalogoModelos.Todos.Single(m => m.Id == id);

    static Dictionary<string, double> Padroes(IModeloNegocio modelo) =>
        modelo.Campos.ToDictionary(c => c.Chave, c => c.ValorPadrao);

    static (ProblemaOtimizacao problema, ModeloGerado gerado) Montar(IModeloNegocio modelo,
        IReadOnlyDictionary<string, double> valores)
    {
        var gerado = modelo.Gerar(valores);
        var tags = new TabelaTags();
        var variaveis = new List<VariavelDecisao>();
        foreach (var v in gerado.Variaveis)
        {
            tags.Adicionar(v.Tag, new Var(variaveis.Count));
            bool inteira = gerado.Tipo == TipoProjeto.Inteiras || (gerado.Tipo == TipoProjeto.Mista && v.Inteira);
            variaveis.Add(new(v.Tag, v.Minimo, v.Minimo, v.Maximo, inteira));
        }
        var objetivo = Parser.Analisar(gerado.Objetivo, tags);
        var restricoes = gerado.Restricoes.Select(r => Parser.Restricao(r, tags)).ToList();
        var problema = new ProblemaOtimizacao(gerado.Nome, gerado.Sentido, variaveis, objetivo.Avaliar,
            restricoes.Select(n => (Func<double[], double>)n.Avaliar).ToList());
        return (problema, gerado);
    }

    static Solucao Resolver(IModeloNegocio modelo, IReadOnlyDictionary<string, double> valores, double segundos = 3)
    {
        var (problema, _) = Montar(modelo, valores);
        return MotorGlobal.Resolver(problema, segundos, new SemProgresso(), CancellationToken.None);
    }

    [Fact]
    public void CatalogoTemCincoModelosComIdsUnicos()
    {
        Assert.Equal(5, CatalogoModelos.Todos.Count);
        Assert.Equal(5, CatalogoModelos.Todos.Select(m => m.Id).Distinct().Count());
        Assert.All(CatalogoModelos.Todos, m =>
        {
            Assert.NotEmpty(m.Nome);
            Assert.NotEmpty(m.Categoria);
            Assert.NotEmpty(m.Descricao);
            Assert.NotEmpty(m.Campos);
        });
    }

    [Fact]
    public void PrecoVendaGeraFormulaEExplicaOResultado()
    {
        var modelo = Modelo("preco-venda");
        var valores = Padroes(modelo);
        var (_, gerado) = Montar(modelo, valores);
        Assert.Equal("(PRECO - 20) * (1000 - 8 * PRECO) - 2000", gerado.Objetivo);
        Assert.Equal(SentidoOtimizacao.Maximizar, gerado.Sentido);
        Assert.Equal(TipoProjeto.Reais, gerado.Tipo);
        Assert.Single(gerado.Variaveis);

        var sol = Resolver(modelo, valores);
        Assert.True(sol.Viol <= 1e-3);
        Assert.InRange(sol.F, 20049.9, 20050.1);
        Assert.InRange(sol.X[0], 72.49, 72.51);
        var explicacao = modelo.ExplicarResultado(valores, gerado, sol.X, sol.F);
        Assert.Contains("72,50", explicacao);
        Assert.Contains("20.050,00", explicacao);
    }

    [Fact]
    public void FreteGeraVariaveisMistaEObjetivoDoGuia()
    {
        var modelo = Modelo("frete");
        var valores = Padroes(modelo);
        var (_, gerado) = Montar(modelo, valores);
        Assert.Equal("NVIAG * (400 * (0.15 + 0.00005 * VEL ^ 2) * 6 + 400 / VEL * 150)", gerado.Objetivo);
        Assert.Equal(new[] { "NVIAG * 28 >= 100" }, gerado.Restricoes);
        Assert.Equal(TipoProjeto.Mista, gerado.Tipo);
        Assert.Equal(SentidoOtimizacao.Minimizar, gerado.Sentido);
        Assert.False(gerado.Variaveis.Single(v => v.Tag == "VEL").Inteira);
        Assert.True(gerado.Variaveis.Single(v => v.Tag == "NVIAG").Inteira);

        var sol = Resolver(modelo, valores);
        Assert.True(sol.Viol <= 1e-3);
        Assert.InRange(sol.F, 7154.5, 7154.8);
        Assert.InRange(sol.X[0], 62.5, 63.5);
        Assert.Equal(4, (int)Math.Round(sol.X[1]));
    }

    [Fact]
    public void LoteEconomicoEncontraORaizDeDoisDSSobreH()
    {
        var modelo = Modelo("lote-economico");
        var valores = Padroes(modelo);
        var (_, gerado) = Montar(modelo, valores);
        Assert.Equal(TipoProjeto.Reais, gerado.Tipo);
        Assert.Equal(SentidoOtimizacao.Minimizar, gerado.Sentido);
        Assert.Equal("LOTE", gerado.Variaveis.Single().Tag);

        var sol = Resolver(modelo, valores);
        Assert.True(sol.Viol <= 1e-3);
        Assert.InRange(sol.X[0], 948.5, 948.9);
        Assert.InRange(sol.F, 3794.6, 3794.9);
        Assert.Contains("Lote de compra sugerido", modelo.ExplicarResultado(valores, gerado, sol.X, sol.F));
    }

    [Fact]
    public void MixProducaoInteiroEncontraVinteESeteUnidadesDeAEquarentaESeisDeB()
    {
        var modelo = Modelo("mix-producao");
        var valores = Padroes(modelo);
        var (_, gerado) = Montar(modelo, valores);
        Assert.Equal(TipoProjeto.Inteiras, gerado.Tipo);
        Assert.Equal(SentidoOtimizacao.Maximizar, gerado.Sentido);
        Assert.All(gerado.Variaveis, v => Assert.True(v.Inteira));

        var sol = Resolver(modelo, valores);
        Assert.True(sol.Viol <= 1e-3);
        Assert.Equal(2460, sol.F, 6);
        Assert.Equal(27, (int)Math.Round(sol.X[0]));
        Assert.Equal(46, (int)Math.Round(sol.X[1]));
        var explicacao = modelo.ExplicarResultado(valores, gerado, sol.X, sol.F);
        Assert.Contains("27 unidades", explicacao);
        Assert.Contains("2.460,00", explicacao);
    }

    [Fact]
    public void MisturaDeIngredientesMinimizaCustoAtendendoProteina()
    {
        var modelo = Modelo("mistura-ingredientes");
        var valores = Padroes(modelo);
        var (problema, gerado) = Montar(modelo, valores);
        Assert.Equal(TipoProjeto.Reais, gerado.Tipo);
        Assert.Equal(SentidoOtimizacao.Minimizar, gerado.Sentido);
        Assert.Equal(2, gerado.Restricoes.Count);

        var sol = MotorGlobal.Resolver(problema, 3, new SemProgresso(), CancellationToken.None);
        Assert.True(sol.Viol <= 1e-3);
        Assert.InRange(sol.X[0], 694.2, 694.7);
        Assert.InRange(sol.X[1], 305.3, 305.8);
        Assert.InRange(sol.F, 2597.1, 2597.4);
        var explicacao = modelo.ExplicarResultado(valores, gerado, sol.X, sol.F);
        Assert.Contains("200,0 kg", explicacao);
        Assert.Contains("2.597,22", explicacao);
    }

    [Fact]
    public void ModelosRecusamDadosInvalidosComMensagemClara()
    {
        var preco = Modelo("preco-venda");
        var vp = Padroes(preco);
        vp["PrecoMaximo"] = 200; // demanda 1000 - 8*200 = -600
        var e1 = Assert.Throws<ArgumentException>(() => preco.Gerar(vp));
        Assert.Contains("demanda estimada ficaria negativa", e1.Message);

        var frete = Modelo("frete");
        var vf = Padroes(frete);
        vf["ViagensMax"] = 3; // precisa de pelo menos 4 viagens
        var e2 = Assert.Throws<ArgumentException>(() => frete.Gerar(vf));
        Assert.Contains("não cabe", e2.Message);

        var lote = Modelo("lote-economico");
        var vl = Padroes(lote);
        vl["LoteMaximo"] = vl["LoteMinimo"];
        Assert.Throws<ArgumentException>(() => lote.Gerar(vl));

        var mix = Modelo("mix-producao");
        var vm = Padroes(mix);
        vm["DemandaMaximaA"] = 10.5;
        var e4 = Assert.Throws<ArgumentException>(() => mix.Gerar(vm));
        Assert.Contains("número inteiro", e4.Message);

        var mistura = Modelo("mistura-ingredientes");
        var vs = Padroes(mistura);
        vs["ProteinaMin"] = 80;
        var e5 = Assert.Throws<ArgumentException>(() => mistura.Gerar(vs));
        Assert.Contains("não atingem", e5.Message);
    }
}
