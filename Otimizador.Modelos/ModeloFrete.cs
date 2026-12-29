using System.Text;
using Otimizador.Core;

namespace Otimizador.Modelos;

// Custo total do frete com velocidade média e quantidade de viagens.
public sealed class ModeloFrete : IModeloNegocio
{
    public string Id => "frete";
    public string Nome => "Frete por viagem (velocidade e número de viagens)";
    public string Categoria => "Logística e transporte";
    public string Descricao => "Calcula a velocidade média e o número de viagens que minimizam o custo total de transporte, considerando combustível, tempo do motorista e capacidade do veículo.";

    public IReadOnlyList<CampoModelo> Campos { get; } = new CampoModelo[]
    {
        new("KM", "Distância de uma viagem", "km", "Distância percorrida por viagem.", 400),
        new("C0", "Consumo base do veículo", "L/km", "Consumo de combustível independente da velocidade.", 0.15),
        new("C1", "Fator de consumo com a velocidade", "(L/km)/(km/h)²", "Quanto o consumo cresce com o quadrado da velocidade.", 0.00005),
        new("Diesel", "Preço do combustível", "R$/L", "Preço por litro do diesel ou combustível usado.", 6),
        new("Hora", "Custo da hora do motorista/veículo", "R$/h", "Valor do tempo de viagem por hora.", 150),
        new("Carga", "Carga total a transportar", "unidades de carga", "Volume total que precisa ser entregue.", 100),
        new("Cap", "Capacidade por viagem", "unidades de carga", "Quanto o veículo consegue levar em uma viagem.", 28),
        new("VelMin", "Velocidade mínima", "km/h", "Menor velocidade média permitida.", 40),
        new("VelMax", "Velocidade máxima", "km/h", "Maior velocidade média permitida.", 100),
        new("ViagensMax", "Máximo de viagens disponível", "viagens", "Limite de viagens que podem ser feitas no período (número inteiro).", 20)
    };

    public ModeloGerado Gerar(IReadOnlyDictionary<string, double> v)
    {
        double km = Formato.Ler(v, "KM", "Distância de uma viagem");
        double c0 = Formato.Ler(v, "C0", "Consumo base do veículo");
        double c1 = Formato.Ler(v, "C1", "Fator de consumo com a velocidade");
        double diesel = Formato.Ler(v, "Diesel", "Preço do combustível");
        double hora = Formato.Ler(v, "Hora", "Custo da hora do motorista/veículo");
        double carga = Formato.Ler(v, "Carga", "Carga total a transportar");
        double cap = Formato.Ler(v, "Cap", "Capacidade por viagem");
        double velMin = Formato.Ler(v, "VelMin", "Velocidade mínima");
        double velMax = Formato.Ler(v, "VelMax", "Velocidade máxima");
        double viagensMax = Formato.Ler(v, "ViagensMax", "Máximo de viagens disponível");

        Formato.Exigir(km > 0, "A distância de uma viagem deve ser maior que zero.");
        Formato.Exigir(c0 >= 0 && c1 >= 0 && diesel >= 0 && hora >= 0, "Consumos, preço do combustível e custo da hora não podem ser negativos.");
        Formato.Exigir(carga > 0, "A carga total deve ser maior que zero.");
        Formato.Exigir(cap > 0, "A capacidade por viagem deve ser maior que zero.");
        Formato.Exigir(velMin > 0, "A velocidade mínima deve ser maior que zero.");
        Formato.Exigir(velMax > velMin, "A velocidade máxima deve ser maior que a velocidade mínima.");
        Formato.Exigir(viagensMax >= 1 && Math.Abs(viagensMax - Math.Round(viagensMax)) < 1e-9,
            "O máximo de viagens deve ser um número inteiro maior ou igual a 1.");
        double viagensInteiro = Math.Round(viagensMax);
        Formato.Exigir(Math.Ceiling(carga / cap - 1e-12) <= viagensInteiro,
            "A carga não cabe no número máximo de viagens informado. Aumente o máximo de viagens ou a capacidade por viagem.");

        string n(double valor) => Formato.N(valor);
        string objetivo = $"NVIAG * ({n(km)} * ({n(c0)} + {n(c1)} * VEL ^ 2) * {n(diesel)} + {n(km)} / VEL * {n(hora)})";
        string restricao = $"NVIAG * {n(cap)} >= {n(carga)}";
        var variaveis = new List<Variavel>
        {
            new("VEL", "Velocidade média", "km/h", velMin, velMax, false),
            new("NVIAG", "Quantidade de viagens", "viagens", 1, viagensInteiro, true)
        };
        return new(Id, Nome, Descricao, TipoProjeto.Mista, SentidoOtimizacao.Minimizar, variaveis, objetivo, new[] { restricao });
    }

    public string ExplicarResultado(IReadOnlyDictionary<string, double> v, ModeloGerado modelo, double[] x, double valorObjetivo)
    {
        double km = v["KM"], c0 = v["C0"], c1 = v["C1"], diesel = v["Diesel"], hora = v["Hora"];
        double velocidade = x[0];
        int viagens = (int)Math.Round(x[1]);
        double combustivel = km * (c0 + c1 * velocidade * velocidade) * diesel;
        double tempo = km / velocidade * hora;
        double porViagem = combustivel + tempo;
        var sb = new StringBuilder();
        sb.AppendLine($"Velocidade econômica: {Formato.Numero(velocidade, "N1")} km/h");
        sb.AppendLine($"Quantidade de viagens: {viagens}");
        sb.AppendLine($"Custo de combustível por viagem: R$ {Formato.Moeda(combustivel)}");
        sb.AppendLine($"Custo do tempo por viagem: R$ {Formato.Moeda(tempo)}");
        sb.AppendLine($"Custo por viagem: R$ {Formato.Moeda(porViagem)}");
        sb.AppendLine();
        sb.AppendLine("Como a conta foi montada:");
        sb.AppendLine("Custo total = viagens × (combustível por viagem + custo do tempo por viagem)");
        sb.AppendLine($"Custo total = {viagens} × R$ {Formato.Moeda(porViagem)} = R$ {Formato.Moeda(valorObjetivo)}");
        return sb.ToString();
    }
}
