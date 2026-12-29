using Otimizador.Core;
using Otimizador.Expressoes;
namespace Otimizador.Motor;

public record Prova(double[]? X, double F, double Limite, bool Provado);

public static class ProvaGlobal
{
    // Branch & Bound: descarta caixas que comprovadamente não melhoram a solução
    public static Prova Provar(ProblemaOtimizacao p, No objetivo, List<No> restricoes, double[]? inicial,
        double segundos, CancellationToken parar)
    {
        double s = p.Sentido == SentidoOtimizacao.Maximizar ? -1 : 1;
        var v = p.Variaveis;
        double[]? melhor = inicial;
        double topo = inicial == null ? double.PositiveInfinity : s * objetivo.Avaliar(inicial);
        double Folga() => double.IsFinite(topo) ? 1e-4 * Math.Max(1, Math.Abs(topo)) : 0;
        double pendente = double.PositiveInfinity; // caixas pequenas demais para dividir
        var fila = new PriorityQueue<Intervalo[], double>();
        fila.Enqueue(v.Select(a => a.EhInteira
            ? new Intervalo(Math.Ceiling(a.Minimo), Math.Floor(a.Maximo))
            : new Intervalo(a.Minimo, a.Maximo)).ToArray(), double.NegativeInfinity);
        var relogio = System.Diagnostics.Stopwatch.StartNew();
        double limite = double.PositiveInfinity;

        while (fila.TryDequeue(out var caixa, out double lb))
        {
            if (lb >= topo - Folga()) { limite = lb; break; }
            if (parar.IsCancellationRequested || relogio.Elapsed.TotalSeconds > segundos || fila.Count > 300000)
            { limite = lb; break; }
            int d = -1;
            double maior = 1e-9;
            for (int i = 0; i < v.Count; i++)
            {
                double largura = (caixa[i].H - caixa[i].L) / (v[i].Maximo - v[i].Minimo);
                if (largura > maior) (d, maior) = (i, largura);
            }
            if (d < 0) { pendente = Math.Min(pendente, lb); continue; }
            double meio = (caixa[d].L + caixa[d].H) / 2;
            if (v[d].EhInteira) meio = Math.Floor(meio);
            foreach (var parte in new[] { new Intervalo(caixa[d].L, meio),
                         new Intervalo(v[d].EhInteira ? meio + 1 : meio, caixa[d].H) })
            {
                var filha = (Intervalo[])caixa.Clone();
                filha[d] = parte;
                if (restricoes.Any(g => AvaliadorIntervalar.Avaliar(g, filha).L > 1e-3)) continue;
                var f = AvaliadorIntervalar.Avaliar(objetivo, filha);
                double baixo = Math.Max(lb, s > 0 ? f.L : -f.H);
                if (baixo >= topo - Folga()) continue;
                var x = filha.Select((a, i) => v[i].EhInteira ? Math.Floor((a.L + a.H) / 2) : (a.L + a.H) / 2).ToArray();
                double fx = s * objetivo.Avaliar(x);
                if (fx < topo && restricoes.All(g => g.Avaliar(x) <= 1e-3)) (melhor, topo) = (x, fx);
                fila.Enqueue(filha, baixo);
            }
        }
        limite = Math.Min(limite, pendente);
        bool provado = limite >= topo - Folga();
        return new(melhor, melhor == null ? double.NaN : s * topo, s * Math.Min(limite, topo), provado);
    }
}
