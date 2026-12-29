using MathNet.Numerics.LinearAlgebra;
using Otimizador.Core;
namespace Otimizador.Motor;

public class NewtonContinuoSolver
{
    static double[] Real(ProblemaOtimizacao p, double[] u) =>
        u.Select((v, i) => p.Variaveis[i].Minimo + v * (p.Variaveis[i].Maximo - p.Variaveis[i].Minimo)).ToArray();

    // Menor é melhor (inverte o sinal ao maximizar) + penalidade das restrições
    static double Custo(ProblemaOtimizacao p, double[] u, double mu)
    {
        var x = Real(p, u);
        double v = p.FuncaoObjetivo(x) * (p.Sentido == SentidoOtimizacao.Maximizar ? -1 : 1);
        foreach (var g in p.RestricoesDesigualdade ?? [])
        {
            double viol = g(x);
            if (double.IsNaN(viol)) return 1e30;
            v += mu * Math.Pow(Math.Max(0, viol), 2);
        }
        return double.IsFinite(v) ? v : 1e30;
    }

    // travadas: índice -> valor real fixo
    public (double[] x, int iter) Resolver(ProblemaOtimizacao p, IReadOnlyDictionary<int, double> travadas)
    {
        double[]? melhor = null;
        double melhorCusto = double.MaxValue;
        int total = 0;
        foreach (double? partida in new double?[] { null, 0.2, 0.5, 0.8 }) // multi-início
        {
            var u = p.Variaveis.Select((v, i) =>
            {
                double faixa = v.Maximo - v.Minimo;
                if (faixa <= 0) return 0.0;
                double alvo = travadas.TryGetValue(i, out var t) ? t : v.ValorInicial;
                double n = travadas.ContainsKey(i) || partida == null ? (alvo - v.Minimo) / faixa : partida.Value;
                return Math.Clamp(n, 0, 1);
            }).ToArray();
            var livres = Enumerable.Range(0, u.Length)
                .Where(i => !travadas.ContainsKey(i) && p.Variaveis[i].Maximo > p.Variaveis[i].Minimo).ToArray();

            foreach (var mu in new[] { 1e2, 1e4, 1e6 })
                for (int it = 0; it < 60 && livres.Length > 0; it++, total++)
                {
                    Func<double[], double> f = z => Custo(p, z, mu);
                    var (g, h) = DerivadorNumerico.Derivar(f, u, livres);
                    // remove variáveis presas no limite
                    var ativos = Enumerable.Range(0, livres.Length).Where(k =>
                        !(u[livres[k]] <= 0 && g[k] > 0) && !(u[livres[k]] >= 1 && g[k] < 0)).ToArray();
                    if (ativos.Length == 0) break;
                    var ga = Vector<double>.Build.Dense(ativos.Length, k => g[ativos[k]]);
                    if (ga.L2Norm() < 1e-7) break;
                    var ha = Matrix<double>.Build.Dense(ativos.Length, ativos.Length, (a, b) => h[ativos[a], ativos[b]]);
                    // Newton regularizado: usa |autovalor| para sempre descer
                    var evd = ha.Evd(Symmetricity.Symmetric);
                    var q = evd.EigenVectors;
                    var y = q.TransposeThisAndMultiply(ga);
                    for (int k = 0; k < y.Count; k++) y[k] /= Math.Max(Math.Abs(evd.EigenValues[k].Real), 1e-6);
                    var d = -(q * y);
                    double f0 = f(u), alfa = 1;
                    bool andou = false;
                    for (; alfa > 1e-10; alfa /= 2) // busca linear com projeção nos limites
                    {
                        var novo = (double[])u.Clone();
                        for (int k = 0; k < ativos.Length; k++)
                            novo[livres[ativos[k]]] = Math.Clamp(u[livres[ativos[k]]] + alfa * d[k], 0, 1);
                        if (f(novo) < f0) { u = novo; andou = true; break; }
                    }
                    if (!andou) break;
                }
            double c = Custo(p, u, 1e6);
            if (c < melhorCusto) { melhorCusto = c; melhor = u; }
        }
        var x = Real(p, melhor ?? new double[p.Variaveis.Count]);
        foreach (var t in travadas) x[t.Key] = t.Value;
        return (x, total);
    }
}

public class OtimizadorHibridoSolver
{
    public ResultadoOtimizacao Resolver(ProblemaOtimizacao p)
    {
        var newton = new NewtonContinuoSolver();
        var (relax, iter) = newton.Resolver(p, new Dictionary<int, double>());
        var inteiras = Enumerable.Range(0, p.Variaveis.Count).Where(i => p.Variaveis[i].EhInteira).ToArray();
        if (inteiras.Length > 12) throw new InvalidOperationException("Máximo de 12 variáveis inteiras nesta versão.");

        var combos = new List<Dictionary<int, double>> { new() };
        foreach (var i in inteiras)
        {
            var v = p.Variaveis[i];
            double lo = Math.Ceiling(v.Minimo), hi = Math.Floor(v.Maximo);
            if (lo > hi) throw new InvalidOperationException($"{v.Nome}: não há inteiro entre os limites.");
            var cand = new[] { Math.Floor(relax[i]), Math.Ceiling(relax[i]) }
                .Select(c => Math.Clamp(c, lo, hi)).Distinct().ToArray();
            combos = combos.SelectMany(b => cand.Select(c => new Dictionary<int, double>(b) { [i] = c })).ToList();
        }

        double[]? melhor = null;
        double melhorValor = 0;
        foreach (var combo in combos)
        {
            var x = relax;
            if (inteiras.Length > 0) { var r = newton.Resolver(p, combo); x = r.x; iter += r.iter; }
            double f = p.FuncaoObjetivo(x);
            bool viavel = double.IsFinite(f) && (p.RestricoesDesigualdade ?? []).All(g => g(x) <= 1e-3);
            if (viavel && (melhor == null || (p.Sentido == SentidoOtimizacao.Minimizar ? f < melhorValor : f > melhorValor)))
                (melhor, melhorValor) = (x, f);
        }
        if (melhor == null)
            return new(false, relax, p.FuncaoObjetivo(relax), new double[0, 0], TipoPontoCritico.FronteiraOuInconclusivo, iter);

        // Hessiana no subespaço contínuo, convertida para unidades originais
        var cont = Enumerable.Range(0, melhor.Length)
            .Where(i => !p.Variaveis[i].EhInteira && p.Variaveis[i].Maximo > p.Variaveis[i].Minimo).ToArray();
        var hess = new double[cont.Length, cont.Length];
        var tipo = TipoPontoCritico.FronteiraOuInconclusivo;
        if (cont.Length > 0)
        {
            double Faixa(int i) => p.Variaveis[i].Maximo - p.Variaveis[i].Minimo;
            var u = melhor.Select((x, i) => Faixa(i) > 0 ? (x - p.Variaveis[i].Minimo) / Faixa(i) : 0).ToArray();
            var (_, h) = DerivadorNumerico.Derivar(z => p.FuncaoObjetivo(z.Select((v, i) =>
                Faixa(i) > 0 ? p.Variaveis[i].Minimo + v * Faixa(i) : melhor[i]).ToArray()), u, cont);
            for (int a = 0; a < cont.Length; a++)
                for (int b = 0; b < cont.Length; b++)
                    hess[a, b] = h[a, b] / (Faixa(cont[a]) * Faixa(cont[b]));
            bool fronteira = cont.Any(i => u[i] < 1e-5 || u[i] > 1 - 1e-5)
                || (p.RestricoesDesigualdade ?? []).Any(g => Math.Abs(g(melhor)) < 1e-2);
            if (!fronteira) tipo = ClassificadorHessiana.Classificar(h);
        }
        return new(true, melhor, melhorValor, hess, tipo, iter);
    }
}
