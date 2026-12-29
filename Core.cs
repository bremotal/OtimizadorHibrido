namespace OtimizadorHibrido;

public enum SentidoOtimizacao { Minimizar, Maximizar }
public enum TipoPontoCritico { MinimoLocal, MaximoLocal, PontoDeSela, FronteiraOuInconclusivo }

public record VariavelDecisao(string Nome, double ValorInicial, double Minimo, double Maximo, bool EhInteira = false);

public record ProblemaOtimizacao(string NomeProblema, SentidoOtimizacao Sentido,
    IReadOnlyList<VariavelDecisao> Variaveis, Func<double[], double> FuncaoObjetivo,
    IReadOnlyList<Func<double[], double>>? RestricoesDesigualdade = null); // g(x) <= 0

public record ResultadoOtimizacao(bool Sucesso, double[] ValoresOtimos, double ValorFuncao,
    double[,] MatrizHessianaContinuo, TipoPontoCritico Classificacao, int Iteracoes);
