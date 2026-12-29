using MathNet.Numerics.LinearAlgebra;
using Otimizador.Core;
namespace Otimizador.Motor;

public record Solucao(double[] X, double F, double Viol, int Avaliacoes);

// Evolução Diferencial (rand/1/bin) com regras de Deb, seguida de refino por Newton
public static class MotorGlobal
{
    public static Solucao Resolver(ProblemaOtimizacao p, double segundos, IProgress<string> progresso, CancellationToken parar)
    {
        int n = p.Variaveis.Count, avaliacoes = 0;
        double sinal = p.Sentido == SentidoOtimizacao.Maximizar ? -1 : 1;
        var lo = p.Variaveis.Select(v => v.EhInteira ? Math.Ceiling(v.Minimo) : v.Minimo).ToArray();
        var hi = p.Variaveis.Select(v => v.EhInteira ? Math.Floor(v.Maximo) : v.Maximo).ToArray();
        for (int i = 0; i < n; i++)
            if (lo[i] > hi[i]) throw new InvalidOperationException($"{p.Variaveis[i].Nome}: não há inteiro nos limites.");

        double Reparar(int i, double v) => Math.Clamp(p.Variaveis[i].EhInteira ? Math.Round(v) : v, lo[i], hi[i]);
        Solucao Avaliar(double[] x)
        {
            avaliacoes++;
            double f = p.FuncaoObjetivo(x), viol = 0;
            foreach (var g in p.RestricoesDesigualdade ?? [])
            {
                double v = g(x);
                viol += double.IsNaN(v) ? 1e30 : Math.Max(0, v);
            }
            if (!double.IsFinite(f)) viol = 1e30;
            return new(x, f, viol, 0);
        }
        bool Melhor(Solucao a, Solucao b) =>
            a.Viol <= 1e-3 && b.Viol <= 1e-3 ? sinal * a.F < sinal * b.F : a.Viol < b.Viol;

        int np = Math.Clamp(10 * n, 40, 200);
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        Solucao? melhor = null;
        for (int rodada = 0; rodada < 3; rodada++) // execuções independentes
        {
            var r = new Random(1 + rodada);
            var pop = Enumerable.Range(0, np).Select(_ =>
                Avaliar(Enumerable.Range(0, n).Select(i => Reparar(i, lo[i] + r.NextDouble() * (hi[i] - lo[i]))).ToArray())).ToArray();
            var topo = pop.Aggregate((a, b) => Melhor(b, a) ? b : a);
            int parado = 0;
            for (int ger = 0; ger < 3000 && parado < 200; ger++, parado++)
            {
                if (parar.IsCancellationRequested || relogio.Elapsed.TotalSeconds > segundos) break;
                for (int k = 0; k < np; k++)
                {
                    int a = r.Next(np), b = r.Next(np), c = r.Next(np), j = r.Next(n);
                    double F = 0.5 + 0.4 * r.NextDouble();
                    var y = (double[])pop[k].X.Clone();
                    for (int i = 0; i < n; i++)
                        if (i == j || r.NextDouble() < 0.9)
                            y[i] = Reparar(i, pop[a].X[i] + F * (pop[b].X[i] - pop[c].X[i]));
                    var t = Avaliar(y);
                    if (!Melhor(pop[k], t)) pop[k] = t;
                    if (Melhor(t, topo))
                    {
                        if (Math.Abs(t.F - topo.F) > 1e-9 * (1 + Math.Abs(topo.F))) parado = 0;
                        topo = t;
                    }
                }
                if (ger % 20 == 0) progresso.Report($"Execução {rodada + 1}/3 · geração {ger} · melhor {topo.F:G7}");
            }
            if (melhor == null || Melhor(topo, melhor)) melhor = topo;
            if (parar.IsCancellationRequested || relogio.Elapsed.TotalSeconds > segundos) break;
        }

        int continuas = p.Variaveis.Count(v => !v.EhInteira);
        if (!parar.IsCancellationRequested && continuas > 0 && continuas <= 30)
        {
            progresso.Report("Refinando por Newton...");
            var partida = p with { Variaveis = p.Variaveis.Select((v, i) => v with { ValorInicial = melhor!.X[i] }).ToList() };
            var fixas = Enumerable.Range(0, n).Where(i => p.Variaveis[i].EhInteira).ToDictionary(i => i, i => melhor!.X[i]);
            var (x, _) = new NewtonContinuoSolver().Resolver(partida, fixas);
            var t = Avaliar(x);
            if (Melhor(t, melhor!)) melhor = t;
        }
        return melhor! with { Avaliacoes = avaliacoes };
    }

    // Gradiente, Hessiana, autovalores e menores principais no subespaço contínuo
    public static string Analisar(ProblemaOtimizacao p, double[] x)
    {
        var cont = Enumerable.Range(0, x.Length).Where(i => !p.Variaveis[i].EhInteira).ToArray();
        if (cont.Length == 0) return "Sem variáveis contínuas: a Hessiana não se aplica.";
        if (cont.Length > 50) return "Mais de 50 contínuas: análise omitida.";
        double[] faixa = p.Variaveis.Select(v => v.Maximo - v.Minimo).ToArray();
        var u = x.Select((v, i) => (v - p.Variaveis[i].Minimo) / faixa[i]).ToArray();
        var (g, h) = DerivadorNumerico.Derivar(z => p.FuncaoObjetivo(z.Select((v, i) =>
            p.Variaveis[i].EhInteira ? x[i] : p.Variaveis[i].Minimo + v * faixa[i]).ToArray()), u, cont);
        var real = Matrix<double>.Build.Dense(cont.Length, cont.Length, (a, b) => h[a, b] / (faixa[cont[a]] * faixa[cont[b]]));

        bool fronteira = cont.Any(i => u[i] < 1e-4 || u[i] > 1 - 1e-4)
            || (p.RestricoesDesigualdade ?? []).Any(r => Math.Abs(r(x)) < 1e-2);
        var s = new System.Text.StringBuilder();
        s.AppendLine("Classificação: " + (fronteira ? "Fronteira (limite ou restrição ativa)" : ClassificadorHessiana.Classificar(h).ToString()));
        s.AppendLine("\nGradiente ∇f");
        for (int a = 0; a < cont.Length; a++)
            s.AppendLine($"  ∂f/∂{p.Variaveis[cont[a]].Nome} = {g[a] / faixa[cont[a]]:G5}");
        s.AppendLine("\nMatriz Hessiana  [" + string.Join(", ", cont.Select(i => p.Variaveis[i].Nome)) + "]");
        for (int a = 0; a < cont.Length; a++)
            s.AppendLine("  " + string.Join("", real.Row(a).Select(v => v.ToString("G5").PadLeft(13))));
        s.AppendLine("\nAutovalores");
        foreach (var l in real.Evd(Symmetricity.Symmetric).EigenValues) s.AppendLine($"  λ = {l.Real:G5}");
        s.AppendLine("\nMenores principais líderes");
        for (int k = 1; k <= Math.Min(10, cont.Length); k++)
            s.AppendLine($"  D{k} = {real.SubMatrix(0, k, 0, k).Determinant():G5}");
        return s.ToString();
    }
}
