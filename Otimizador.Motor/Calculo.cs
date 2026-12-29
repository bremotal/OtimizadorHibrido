using MathNet.Numerics.LinearAlgebra;
using Otimizador.Core;
namespace Otimizador.Motor;

// Trabalha em variáveis normalizadas [0,1]
public static class DerivadorNumerico
{
    public const double H = 1e-4;

    public static (Vector<double> g, Matrix<double> h) Derivar(Func<double[], double> f, double[] u, int[] livres)
    {
        int n = livres.Length;
        var c = (double[])u.Clone();
        foreach (var i in livres) c[i] = Math.Clamp(c[i], H, 1 - H); // estêncil dentro dos limites
        var g = Vector<double>.Build.Dense(n);
        var h = Matrix<double>.Build.Dense(n, n);
        double F(int a, double da, int b = -1, double db = 0)
        {
            var p = (double[])c.Clone();
            p[livres[a]] += da;
            if (b >= 0) p[livres[b]] += db;
            return f(p);
        }
        double f0 = f(c);
        for (int i = 0; i < n; i++)
        {
            double mais = F(i, H), menos = F(i, -H);
            g[i] = (mais - menos) / (2 * H);
            h[i, i] = (mais - 2 * f0 + menos) / (H * H);
            for (int j = i + 1; j < n; j++)
                h[i, j] = h[j, i] = (F(i, H, j, H) - F(i, H, j, -H) - F(i, -H, j, H) + F(i, -H, j, -H)) / (4 * H * H);
        }
        return (g, h);
    }
}

public static class ClassificadorHessiana
{
    public static TipoPontoCritico Classificar(Matrix<double> h)
    {
        var l = h.Evd(Symmetricity.Symmetric).EigenValues.Select(z => z.Real).ToArray();
        double tol = 1e-6 * Math.Max(1, l.Max(Math.Abs));
        if (l.All(v => v > tol)) return TipoPontoCritico.MinimoLocal;
        if (l.All(v => v < -tol)) return TipoPontoCritico.MaximoLocal;
        if (l.Any(v => v > tol) && l.Any(v => v < -tol)) return TipoPontoCritico.PontoDeSela;
        return TipoPontoCritico.FronteiraOuInconclusivo;
    }
}
