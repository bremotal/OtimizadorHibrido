using System.Globalization;
using System.Text.RegularExpressions;

namespace Otimizador.Expressoes;

public record ResultadoManutencao(string Objetivo, IReadOnlyList<string> Restricoes, IReadOnlyList<string> Avisos);

// Renomeia TAGs e remove das fórmulas os termos que dependem de variáveis excluídas.
public static class ManutencaoFormulas
{
    static readonly Regex Identificador = new(@"(?<![A-Za-z0-9_.])[A-Za-z][A-Za-z0-9_]*", RegexOptions.Compiled);
    static readonly Regex TagValida = new(@"^[A-Za-z][A-Za-z0-9_]*$", RegexOptions.Compiled);

    // Troca apenas a TAG inteira, preservando nomes de funções, números em notação científica e TAGs maiores.
    public static bool ContemTag(string texto, string tag)
    {
        if (string.IsNullOrWhiteSpace(texto) || string.IsNullOrWhiteSpace(tag)) return false;
        return Identificador.Matches(texto).Any(m => string.Equals(m.Value, tag, StringComparison.OrdinalIgnoreCase));
    }

    public static string RenomearTag(string texto, string antigo, string novo)
    {
        if (string.IsNullOrEmpty(texto) || string.IsNullOrWhiteSpace(antigo) || string.IsNullOrWhiteSpace(novo)) return texto;
        return Identificador.Replace(texto, m =>
            string.Equals(m.Value, antigo, StringComparison.OrdinalIgnoreCase) ? novo : m.Value);
    }

    // Uma variável recém-criada entra na função objetivo com coeficiente zero:
    // o valor do problema não muda, mas a TAG já fica pronta para receber o termo real.
    public static string AdicionarTermoNeutro(string objetivo, string tag)
    {
        if (!TagValida.IsMatch(tag)) throw new FormatException($"TAG inválida: '{tag}'.");
        if (ContemTag(objetivo, tag)) return objetivo;
        var baseTexto = (objetivo ?? "").Trim();
        return baseTexto.Length == 0 ? $"0*{tag}" : $"{baseTexto} + 0*{tag}";
    }

    // Objetivo: remove os termos que dependem das variáveis excluídas. Numa soma/subtração o
    // termo dependente some; se uma variável era um fator direto de um produto (NVIAG * custo),
    // o restante do produto é preservado. Quociente, potência ou função que dependam da variável
    // removem o termo inteiro, para não deixar constantes artificiais.
    // Restrições: qualquer condição que cite uma variável excluída é removida por inteiro,
    // pois uma restrição parcial poderia liberar soluções inválidas.
    public static ResultadoManutencao RemoverVariaveis(string objetivo, string restricoes,
        IReadOnlyDictionary<string, int> variaveis, IEnumerable<string> tagsRemovidas)
    {
        var removidas = new HashSet<string>(
            tagsRemovidas.Where(t => !string.IsNullOrWhiteSpace(t)), StringComparer.OrdinalIgnoreCase);
        var condicoes = (restricoes ?? "").Split('\n',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
        var avisos = new List<string>();
        if (removidas.Count == 0) return new(objetivo ?? "", condicoes, avisos);

        var tabela = new TabelaTags();
        var nomes = new Dictionary<int, string>();
        var indicesRemovidos = new HashSet<int>();
        foreach (var (tag, indice) in variaveis)
        {
            if (tabela.TryAdicionar(tag, new Var(indice))) nomes[indice] = tag;
            if (removidas.Contains(tag)) indicesRemovidos.Add(indice);
        }

        string novoObjetivo = objetivo ?? "";
        if (removidas.Any(t => ContemTag(objetivo ?? "", t)))
        {
            try
            {
                var podada = Podar(Parser.Analisar(objetivo!, tabela), indicesRemovidos);
                novoObjetivo = podada is null ? "" : ImpressoraFormulas.Imprimir(podada, nomes);
            }
            catch (FormatException ex)
            {
                novoObjetivo = "";
                avisos.Add($"A função objetivo usava a variável excluída e não pôde ser interpretada; ela foi limpa ({ex.Message}).");
            }
        }

        var novasCondicoes = new List<string>();
        foreach (var linha in condicoes)
        {
            if (removidas.Any(t => ContemTag(linha, t)))
                avisos.Add($"Restrição removida porque dependia da variável excluída: {linha}");
            else
                novasCondicoes.Add(linha);
        }
        return new(novoObjetivo, novasCondicoes, avisos);
    }

    static bool Contem(No no, HashSet<int> removidos) => no switch
    {
        Num => false,
        Var v => removidos.Contains(v.I),
        Neg n => Contem(n.A, removidos),
        Bin o => Contem(o.A, removidos) || Contem(o.B, removidos),
        Fun f => f.Args.Any(a => Contem(a, removidos)),
        _ => false
    };

    static No? Podar(No no, HashSet<int> removidos)
    {
        if (!Contem(no, removidos)) return no;
        switch (no)
        {
            case Var: return null;
            case Neg n:
                var a = Podar(n.A, removidos);
                return a is null ? null : Simplificar(new Neg(a));
            case Bin o when o.Op is '+' or '-':
                var esq = Podar(o.A, removidos);
                var dir = Podar(o.B, removidos);
                if (esq is null && dir is null) return null;
                if (o.Op == '+')
                    return esq is null ? dir : dir is null ? esq : Simplificar(new Bin('+', esq, dir));
                if (dir is null) return esq;
                if (esq is null) return Simplificar(new Neg(dir));
                return Simplificar(new Bin('-', esq, dir));
            case Bin o when o.Op == '*':
                // Um fator que é diretamente a variável excluída é retirado do produto, preservando os demais.
                bool esqEraVariavelRemovida = o.A is Var ve && removidos.Contains(ve.I);
                bool dirEraVariavelRemovida = o.B is Var vd && removidos.Contains(vd.I);
                var esqProd = Podar(o.A, removidos);
                var dirProd = Podar(o.B, removidos);
                if (esqProd is null && dirProd is null) return null;
                if (esqProd is null) return esqEraVariavelRemovida ? dirProd : null;
                if (dirProd is null) return dirEraVariavelRemovida ? esqProd : null;
                return Simplificar(new Bin('*', esqProd, dirProd));
            case Bin o:
                var e = Podar(o.A, removidos);
                if (e is null) return null;
                var d = Podar(o.B, removidos);
                if (d is null) return null;
                return Simplificar(new Bin(o.Op, e, d));
            case Fun f:
                var args = f.Args.Select(arg => Podar(arg, removidos)).ToArray();
                if (args.Any(arg => arg is null)) return null;
                return new Fun(f.Nome, args.Select(arg => arg!).ToArray());
            default:
                return no;
        }
    }

    static bool EhZero(No no) => no is Num n && n.V == 0;
    static bool EhUm(No no) => no is Num n && n.V == 1;

    static No Simplificar(No no)
    {
        switch (no)
        {
            case Neg n when n.A is Num a:
                return new Num(-a.V);
            case Neg n when n.A is Neg m:
                return m.A;
            case Bin o when o.A is Num x && o.B is Num y:
                {
                    double? r = o.Op switch
                    {
                        '+' => x.V + y.V,
                        '-' => x.V - y.V,
                        '*' => x.V * y.V,
                        '/' when y.V != 0 => x.V / y.V,
                        '^' when !(x.V == 0 && y.V <= 0) => Math.Pow(x.V, y.V),
                        _ => null
                    };
                    if (r is double v && double.IsFinite(v)) return new Num(v);
                    return o;
                }
            case Bin o:
                switch (o.Op)
                {
                    case '+':
                        if (EhZero(o.A)) return o.B;
                        if (EhZero(o.B)) return o.A;
                        break;
                    case '-':
                        if (EhZero(o.B)) return o.A;
                        if (EhZero(o.A)) return Simplificar(new Neg(o.B));
                        break;
                    case '*':
                        if (EhUm(o.A)) return o.B;
                        if (EhUm(o.B)) return o.A;
                        if (EhZero(o.A) || EhZero(o.B)) return new Num(0);
                        break;
                    case '/':
                        if (EhUm(o.B)) return o.A;
                        break;
                    case '^':
                        if (EhUm(o.B)) return o.A;
                        if (EhUm(o.A)) return new Num(1);
                        if (EhZero(o.B) && !EhZero(o.A)) return new Num(1);
                        break;
                }
                return o;
            default:
                return no;
        }
    }
}

// Devolve uma expressão textual equivalente à árvore, com parênteses apenas onde necessários.
public static class ImpressoraFormulas
{
    public static string Imprimir(No no, IReadOnlyDictionary<int, string> nomes) => Imprimir(no, nomes, 0);

    static string Imprimir(No no, IReadOnlyDictionary<int, string> nomes, int precedenciaMinima)
    {
        string s;
        switch (no)
        {
            case Num n:
                s = Formatar(n.V);
                break;
            case Var v:
                s = nomes.TryGetValue(v.I, out var nome) ? nome : $"x{v.I}";
                break;
            case Neg n:
                s = "-" + Imprimir(n.A, nomes, 3);
                break;
            case Bin o:
                int prec = Precedencia(o.Op);
                if (o.Op == '^')
                    s = $"{Imprimir(o.A, nomes, prec + 1)} ^ {Imprimir(o.B, nomes, prec)}";
                else
                {
                    int dirMin = o.Op is '-' or '/' ? prec + 1 : prec;
                    s = $"{Imprimir(o.A, nomes, prec)} {o.Op} {Imprimir(o.B, nomes, dirMin)}";
                }
                break;
            case Fun f:
                s = $"{f.Nome}({string.Join(", ", f.Args.Select(a => Imprimir(a, nomes, 0)))})";
                break;
            default:
                s = "0";
                break;
        }
        return Precedencia(no) < precedenciaMinima ? $"({s})" : s;
    }

    static string Formatar(double v)
    {
        if (v == 0) return "0";
        double abs = Math.Abs(v);
        // Mantém constantes pequenas (ex.: 0.00005) legíveis para o usuário; fora dessa faixa usa ida e volta exata.
        return abs >= 1e-9 && abs < 1e12
            ? v.ToString("0.###############", CultureInfo.InvariantCulture)
            : v.ToString("R", CultureInfo.InvariantCulture);
    }

    static int Precedencia(char op) => op switch { '+' or '-' => 1, '*' or '/' => 2, _ => 4 };
    static int Precedencia(No no) => no switch { Bin o => Precedencia(o.Op), Neg => 3, _ => 5 };
}
