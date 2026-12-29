using System.Globalization;
using System.Text.RegularExpressions;
namespace Otimizador.Expressoes;

public class TabelaTags
{
    readonly Dictionary<string, No> tags = new(StringComparer.OrdinalIgnoreCase);

    public void Adicionar(string tag, No no)
    {
        if (!Regex.IsMatch(tag, "^[A-Za-z][A-Za-z0-9_]*$"))
            throw new FormatException($"TAG inválida: '{tag}' (use letras, números e _, começando por letra).");
        if (Fun.Aridade.ContainsKey(tag)) throw new FormatException($"TAG '{tag}' é nome de função.");
        if (!tags.TryAdd(tag, no)) throw new FormatException($"TAG repetida: '{tag}'.");
    }

    public bool TryAdicionar(string tag, No no)
    {
        if (!Regex.IsMatch(tag, "^[A-Za-z][A-Za-z0-9_]*$") || Fun.Aridade.ContainsKey(tag)) return false;
        return tags.TryAdd(tag, no);
    }

    public No Buscar(string tag) =>
        tags.TryGetValue(tag, out var no) ? no : throw new FormatException($"TAG desconhecida: '{tag}'.");
}

public class Parser
{
    readonly string s;
    readonly TabelaTags tags;
    int p;
    Parser(string texto, TabelaTags t) { s = texto; tags = t; }

    public static No Analisar(string texto, TabelaTags tags)
    {
        var parser = new Parser(texto, tags);
        var no = parser.Soma();
        parser.Espacos();
        if (parser.p < texto.Length) throw parser.Erro("símbolo inesperado");
        return no;
    }

    // Restrição convertida para g(x) <= 0
    public static No Restricao(string texto, TabelaTags tags, double tolIgualdade = 1e-3)
    {
        var m = Regex.Match(texto, "^([^<>=]+)(<=|>=|=)([^<>=]+)$");
        if (!m.Success) throw new FormatException($"Restrição precisa de <=, >= ou =: '{texto}'");
        No a = Analisar(m.Groups[1].Value, tags), b = Analisar(m.Groups[3].Value, tags);
        return m.Groups[2].Value switch
        {
            "<=" => new Bin('-', a, b),
            ">=" => new Bin('-', b, a),
            _ => new Bin('-', new Fun("abs", [new Bin('-', a, b)]), new Num(tolIgualdade))
        };
    }

    FormatException Erro(string m) => new($"{m} na posição {p + 1} de '{s}'");
    void Espacos() { while (p < s.Length && char.IsWhiteSpace(s[p])) p++; }
    bool Come(char c)
    {
        Espacos();
        if (p >= s.Length || s[p] != c) return false;
        p++;
        return true;
    }

    No Soma()
    {
        var a = Produto();
        while (true)
            if (Come('+')) a = new Bin('+', a, Produto());
            else if (Come('-')) a = new Bin('-', a, Produto());
            else return a;
    }

    No Produto()
    {
        var a = Unario();
        while (true)
            if (Come('*')) a = new Bin('*', a, Unario());
            else if (Come('/')) a = new Bin('/', a, Unario());
            else return a;
    }

    No Unario() => Come('-') ? new Neg(Unario()) : Come('+') ? Unario() : Potencia();

    No Potencia()
    {
        var a = Primario();
        return Come('^') ? new Bin('^', a, Unario()) : a; // associa à direita
    }

    No Primario()
    {
        if (Come('('))
        {
            var e = Soma();
            if (!Come(')')) throw Erro("falta ')'");
            return e;
        }
        var m = Regex.Match(s[p..], @"^(\d+(\.\d*)?|\.\d+)([eE][+-]?\d+)?");
        if (m.Success) { p += m.Length; return new Num(double.Parse(m.Value, CultureInfo.InvariantCulture)); }
        m = Regex.Match(s[p..], "^[A-Za-z][A-Za-z0-9_]*");
        if (!m.Success) throw Erro("esperado número, TAG ou '('");
        p += m.Length;
        if (!Come('(')) return tags.Buscar(m.Value);
        if (!Fun.Aridade.TryGetValue(m.Value, out int n)) throw Erro($"função desconhecida '{m.Value}'");
        var args = new List<No> { Soma() };
        while (Come(',')) args.Add(Soma());
        if (!Come(')') || args.Count != n) throw Erro($"{m.Value} exige {n} argumento(s)");
        return new Fun(m.Value.ToLowerInvariant(), args.ToArray());
    }
}
