namespace Otimizador.Expressoes;

// Árvore de expressão: a mesma estrutura serve à avaliação numérica e à intervalar.
public abstract record No { public abstract double Avaliar(double[] x); }
public sealed record Num(double V) : No { public override double Avaliar(double[] x) => V; }
public sealed record Var(int I) : No { public override double Avaliar(double[] x) => x[I]; }
public sealed record Neg(No A) : No { public override double Avaliar(double[] x) => -A.Avaliar(x); }

public sealed record Bin(char Op, No A, No B) : No
{
    public override double Avaliar(double[] x)
    {
        double a = A.Avaliar(x), b = B.Avaliar(x);
        return Op switch { '+' => a + b, '-' => a - b, '*' => a * b, '/' => a / b, _ => Math.Pow(a, b) };
    }
}

public sealed record Fun(string Nome, No[] Args) : No
{
    public static readonly Dictionary<string, int> Aridade = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sqrt"] = 1, ["exp"] = 1, ["ln"] = 1, ["log10"] = 1, ["abs"] = 1,
        ["sin"] = 1, ["cos"] = 1, ["min"] = 2, ["max"] = 2
    };

    public override double Avaliar(double[] x)
    {
        double a = Args[0].Avaliar(x);
        return Nome switch
        {
            "sqrt" => Math.Sqrt(a), "exp" => Math.Exp(a), "ln" => Math.Log(a),
            "log10" => Math.Log10(a), "abs" => Math.Abs(a), "sin" => Math.Sin(a), "cos" => Math.Cos(a),
            "min" => Math.Min(a, Args[1].Avaliar(x)),
            _ => Math.Max(a, Args[1].Avaliar(x))
        };
    }
}
