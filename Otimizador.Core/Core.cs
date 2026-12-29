namespace Otimizador.Core;

public enum SentidoOtimizacao { Minimizar, Maximizar }
public enum TipoPontoCritico { MinimoLocal, MaximoLocal, PontoDeSela, FronteiraOuInconclusivo }
public enum TipoProjeto { Reais, Inteiras, Mista }

// Variável do motor, já traduzida para o índice usado nas expressões.
public record VariavelDecisao(string Nome, double ValorInicial, double Minimo, double Maximo, bool EhInteira = false);

// Modelo de domínio usado pela interface e pela persistência.
public record Variavel(string Tag, string Descricao, string Unidade,
    double Minimo, double Maximo, bool Inteira = false);
public record Constante(string Tag, string Descricao, double Valor);

public record ProblemaOtimizacao(string NomeProblema, SentidoOtimizacao Sentido,
    IReadOnlyList<VariavelDecisao> Variaveis, Func<double[], double> FuncaoObjetivo,
    IReadOnlyList<Func<double[], double>>? RestricoesDesigualdade = null); // g(x) <= 0

public record ResultadoOtimizacao(bool Sucesso, double[] ValoresOtimos, double ValorFuncao,
    double[,] MatrizHessianaContinuo, TipoPontoCritico Classificacao, int Iteracoes);
