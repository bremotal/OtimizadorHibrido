using OtimizadorHibrido.Expressoes;
namespace OtimizadorHibrido;

public readonly record struct Intervalo(double L, double H)
{
    public static readonly Intervalo Tudo = new(double.NegativeInfinity, double.PositiveInfinity);
    // arredonda para fora para o limite continuar válido
    public static Intervalo De(double l, double h) =>
        double.IsNaN(l) || double.IsNaN(h) ? Tudo : new(Math.BitDecrement(l), Math.BitIncrement(h));
}

public record Prova(double[]? X, double F, double Limite, bool Provado);

public static class ProvaGlobal
{
    static Intervalo Mul(Intervalo a, Intervalo b)
    {
        static double M(double x, double y) => x == 0 || y == 0 ? 0 : x * y;
        double p = M(a.L, b.L), q = M(a.L, b.H), r = M(a.H, b.L), s = M(a.H, b.H);
        return Intervalo.De(Math.Min(Math.Min(p, q), Math.Min(r, s)), Math.Max(Math.Max(p, q), Math.Max(r, s)));
    }
    static Intervalo Inv(Intervalo a) => a.L <= 0 && a.H >= 0 ? Intervalo.Tudo : Intervalo.De(1 / a.H, 1 / a.L);
    // funções crescentes, com folga para o erro de arredondamento
    static Intervalo Cresce(Func<double, double> f, double l, double h)
    {
        double a = f(l), b = f(h);
        return Intervalo.De(double.IsFinite(a) ? a - 1e-12 * Math.Abs(a) : a, double.IsFinite(b) ? b + 1e-12 * Math.Abs(b) : b);
    }
    static Intervalo Ln(Intervalo a) => a.H < 0 ? Intervalo.Tudo : Cresce(Math.Log, Math.Max(0, a.L), a.H);
    static Intervalo Pot(Intervalo a, Intervalo b)
    {
        if (b.L == b.H && b.L == Math.Floor(b.L))
        {
            double n = Math.Abs(b.L);
            if (n == 0) return new(1, 1);
            Intervalo r;
            if (n % 2 == 1) r = Cresce(x => Math.Pow(x, n), a.L, a.H);
            else
            {
                double menor = a.L <= 0 && a.H >= 0 ? 0 : Math.Min(Math.Abs(a.L), Math.Abs(a.H));
                r = Cresce(x => Math.Pow(x, n), menor, Math.Max(Math.Abs(a.L), Math.Abs(a.H)));
            }
            return b.L > 0 ? r : Inv(r);
        }
        var e = Mul(b, Ln(a));
        return Cresce(Math.Exp, e.L, e.H);
    }
    static Intervalo Cos(Intervalo a)
    {
        if (!(a.H - a.L < 2 * Math.PI)) return new(-1, 1);
        double p = Math.Cos(a.L), q = Math.Cos(a.H), l = Math.Min(p, q) - 1e-12, h = Math.Max(p, q) + 1e-12;
        for (double k = Math.Ceiling(a.L / Math.PI); k * Math.PI <= a.H; k++)
            if (Math.Abs(k % 2) == 0) h = 1; else l = -1;
        return new(l, h);
    }

    static Intervalo Calc(No no, Intervalo[] x)
    {
        switch (no)
        {
            case Num n: return new(n.V, n.V);
            case Var v: return x[v.I];
            case Neg g: { var a = Calc(g.A, x); return new(-a.H, -a.L); }
            case Bin o:
            {
                Intervalo a = Calc(o.A, x), b = Calc(o.B, x);
                return o.Op switch
                {
                    '+' => Intervalo.De(a.L + b.L, a.H + b.H), '-' => Intervalo.De(a.L - b.H, a.H - b.L),
                    '*' => Mul(a, b), '/' => Mul(a, Inv(b)), _ => Pot(a, b)
                };
            }
            case Fun f:
            {
                var a = Calc(f.Args[0], x);
                var b = f.Args.Length > 1 ? Calc(f.Args[1], x) : a;
                return f.Nome switch
                {
                    "sqrt" => a.H < 0 ? Intervalo.Tudo : Cresce(Math.Sqrt, Math.Max(0, a.L), a.H),
                    "exp" => Cresce(Math.Exp, a.L, a.H),
                    "ln" => Ln(a),
                    "log10" => Mul(Ln(a), Intervalo.De(1 / Math.Log(10), 1 / Math.Log(10))),
                    "abs" => a.L >= 0 ? a : a.H <= 0 ? new(-a.H, -a.L) : new(0, Math.Max(-a.L, a.H)),
                    "cos" => Cos(a),
                    "sin" => Cos(Intervalo.De(a.L - Math.PI / 2, a.H - Math.PI / 2)),
                    "min" => new(Math.Min(a.L, b.L), Math.Min(a.H, b.H)),
                    _ => new(Math.Max(a.L, b.L), Math.Max(a.H, b.H))
                };
            }
            default: return Intervalo.Tudo;
        }
    }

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
                if (restricoes.Any(g => Calc(g, filha).L > 1e-3)) continue;
                var f = Calc(objetivo, filha);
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
