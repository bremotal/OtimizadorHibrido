# Catálogo de Modelos de Negócio — Otimizador Híbrido

**Status:** ✅ disponível no modo Guiado · 🟡 planejado para os próximos lotes

O motor de otimização é genérico. Um **modelo de negócio** é uma receita que traduz dados
conhecidos do usuário (custos, demanda, capacidades etc.) em variáveis, função objetivo e
restrições. Não existe uma lista finita de modelos possíveis: qualquer decisão que possa ser
descrita por uma função e restrições matemáticas pode virar um modelo novo.

Os modelos abaixo foram organizados por família e prioridade para uso por pessoas leigas.

## 1. Modelos disponíveis no modo Guiado

| Modelo | Pergunta que responde | Decisão principal | Sentido |
|---|---|---|---|
| Preço ideal de venda | Qual preço maximiza o lucro com custo e demanda linear? | Preço | Maximizar lucro |
| Frete por viagem | Qual velocidade e quantas viagens minimizam o frete? | Velocidade e nº de viagens | Minimizar custo |
| Lote econômico de compra (EOQ) | Qual tamanho de pedido equilibra custo de pedir e estocar? | Lote | Minimizar custo |
| Mix de produção (dois produtos) | Quanto produzir de A e B com máquina e mão de obra limitadas? | Quantidades inteiras | Maximizar margem |
| Mistura de dois ingredientes | Quanto usar de cada ingrediente para atingir proteína mínima pelo menor custo? | Quantidades em kg | Minimizar custo |

### 1.1 Preço ideal de venda

- Entradas: custo variável por unidade, custo fixo, demanda base, sensibilidade ao preço, preço mínimo e máximo.
- Fórmula gerada: `(PRECO - custo) * (demanda_base - sensibilidade * PRECO) - custo_fixo`.
- Padrão de teste: custo 20, fixo 2000, demanda 1000, sensibilidade 8, preço entre 20 e 100.
- Resultado esperado: preço ≈ 72,50 e lucro máximo ≈ 20.050,00.
- O modelo valida se a demanda não fica negativa dentro da faixa de preços informada.

### 1.2 Frete por viagem

- Entradas: distância, consumo base, fator de consumo com a velocidade, preço do combustível, custo da hora, carga total, capacidade por viagem, faixa de velocidade e máximo de viagens.
- Fórmula gerada: `NVIAG * (KM * (C0 + C1 * VEL^2) * DIESEL + KM / VEL * HORA)`.
- Restrição: `NVIAG * CAP >= CARGA`; `NVIAG` é inteira.
- Padrão de teste: o mesmo exemplo do guia (KM=400, C0=0,15, C1=0,00005, DIESEL=6, HORA=150, CARGA=100, CAP=28).
- Resultado esperado: VEL ≈ 63 km/h, NVIAG = 4, custo ≈ 7.154,6.

### 1.3 Lote econômico de compra (EOQ)

- Entradas: demanda anual, custo por pedido, custo de armazenagem por unidade/ano, lote mínimo e máximo.
- Fórmula gerada: `(DEMANDA_ANUAL * CUSTO_PEDIDO) / LOTE + (CUSTO_ARMAZENAGEM * LOTE) / 2`.
- Padrão de teste: demanda 12.000, custo por pedido 150, armazenagem 4, lote entre 1 e 12.000.
- Resultado esperado: lote ≈ 948,68 unidades e custo mínimo ≈ R$ 3.794,73 por ano.

### 1.4 Mix de produção (dois produtos)

- Entradas: margem e consumo de horas (máquina e trabalho) de cada produto, horas disponíveis de máquina e trabalho e demanda máxima de cada produto.
- Objetivo: `MARGEM_A * QTD_A + MARGEM_B * QTD_B`.
- Restrições: horas de máquina e horas de trabalho disponíveis; quantidades inteiras entre 0 e a demanda máxima.
- Padrão de teste: margens 40 e 30; produto A consome 2 h de máquina e 1 h de trabalho; produto B consome 1 h de máquina e 2 h de trabalho; disponíveis 100 h de máquina e 120 h de trabalho; demandas máximas 60 e 80.
- Resultado esperado: 27 unidades de A e 46 de B, margem total R$ 2.460,00.

### 1.5 Mistura de dois ingredientes

- Entradas: quantidade total da mistura, teor mínimo de proteína, teores de proteína dos dois ingredientes e custos por kg.
- Objetivo: `CUSTO_1 * QTD_1 + CUSTO_2 * QTD_2` (minimizar).
- Restrições: quantidade total mínima e proteína mínima ponderada pelos percentuais.
- Padrão de teste: 1.000 kg, mínimo de 20% de proteína; ingrediente 1 com 9% e R$ 2,20/kg; ingrediente 2 com 45% e R$ 3,50/kg.
- Resultado esperado: ≈ 694,4 kg do ingrediente 1 e 305,6 kg do ingrediente 2; custo mínimo ≈ R$ 2.597,22.

## 2. Catálogo completo por família

### 2.1 Preço, vendas e lucro

| Modelo | O que responde | Status |
|---|---|---|
| Preço ideal de venda (demanda linear) | Preço que maximiza lucro com custo fixo e variável | ✅ |
| Preço com demanda em curva de potência | Preço ótimo quando a elasticidade é constante | 🟡 |
| Preço para dois segmentos de clientes | Preços diferentes por público, respeitando a demanda de cada um | 🟡 |
| Preço promocional com meta de margem ou volume | Desconto que atende uma meta sem destruir a margem | 🟡 |
| Mix de vendas com vários produtos | Quanto vender de cada produto com recursos compartilhados | 🟡 |
| Política de descontos por faixa de quantidade | Faixas de desconto que maximizam o lucro total | 🟡 |

### 2.2 Custos, compras e estoque

| Modelo | O que responde | Status |
|---|---|---|
| Lote econômico de compra (EOQ) | Tamanho de pedido que minimiza pedidos + armazenagem | ✅ |
| Lote econômico de produção | Tamanho de lote de fabricação com preparação de máquina | 🟡 |
| Compra com desconto por quantidade | Vale comprar mais para obter desconto? | 🟡 |
| Escolha de fornecedores | Qual fornecedor/combinação atende preço, prazo e capacidade | 🟡 |
| Ponto de reposição e estoque de segurança | Quando comprar e quanto manter de reserva | 🟡 |
| Compras com restrição de capital de giro | Como comprar mais gastando o caixa disponível | 🟡 |

### 2.3 Produção e recursos

| Modelo | O que responde | Status |
|---|---|---|
| Mix de produção (dois produtos) | Quanto produzir de A e B com recursos limitados | ✅ |
| Mix de produção com vários produtos | Versão genérica do mix para N produtos e M recursos | 🟡 |
| Programação com horas extras | Quando vale pagar hora extra em vez de perder capacidade | 🟡 |
| Dimensionamento de equipe e turnos | Quantas pessoas por turno e por dia | 🟡 |
| Corte de estoque (barras, bobinas, chapas) | Como cortar com o menor desperdício | 🟡 |
| Sequenciamento de tarefas em máquinas | Ordem de produção que reduz atrasos e trocas | 🟡 |
| Planejamento agregado de produção | Produzir antecipado ou contratar capacidade extra | 🟡 |

### 2.4 Mistura e formulação

| Modelo | O que responde | Status |
|---|---|---|
| Mistura de dois ingredientes | Menor custo atendendo quantidade e proteína mínima | ✅ |
| Ração ou dieta com vários nutrientes | Formulação com vários ingredientes e exigências nutricionais | 🟡 |
| Blenda de combustíveis ou liga metálica | Mistura com especificações mínimas/máximas de componentes | 🟡 |
| Formulação de fertilizante | Menor custo atendendo teores de nitrogênio, fósforo e potássio | 🟡 |
| Mistura com disponibilidade limitada de estoque | Formulação respeitando o estoque de cada ingrediente | 🟡 |

### 2.5 Logística e distribuição

| Modelo | O que responde | Status |
|---|---|---|
| Frete por viagem | Velocidade e número de viagens que minimizam custo | ✅ |
| Transporte entre origens e destinos | Quanto enviar de cada fábrica para cada cliente | 🟡 |
| Roteirização de entregas | Sequência de visitas e rotas de veículos | 🟡 |
| Localização de centro de distribuição | Onde instalar para reduzir custo total | 🟡 |
| Carregamento de caminhões | Como distribuir cargas para aproveitar melhor cada veículo | 🟡 |
| Modais de transporte | Rodoviário, ferroviário ou marítimo conforme custo e prazo | 🟡 |

### 2.6 Finanças e investimentos

| Modelo | O que responde | Status |
|---|---|---|
| Seleção de projetos com orçamento limitado | Conjunto de projetos com maior retorno dentro do capital disponível | 🟡 |
| Carteira de investimentos | Distribuição entre ativos equilibrando retorno e risco | 🟡 |
| Alocação de caixa entre linhas de crédito | Qual combinação de crédito custa menos | 🟡 |
| Planejamento de pagamentos e recebimentos | Como usar o caixa disponível ao longo do tempo | 🟡 |

### 2.7 Marketing e alocação de recursos

| Modelo | O que responde | Status |
|---|---|---|
| Distribuição de verba entre canais | Quanto investir em cada canal com retorno decrescente | 🟡 |
| Seleção de mídia e alcance | Combinação de anúncios que maximiza alcance ou vendas | 🟡 |
| Alocação de equipe comercial por território | Como distribuir vendedores entre regiões | 🟡 |

### 2.8 Pessoas e serviços

| Modelo | O que responde | Status |
|---|---|---|
| Escala de turnos com cobertura mínima | Quantos e quais turnos cumprem a cobertura | 🟡 |
| Alocação de técnicos a chamados | Quem atende cada chamado com menor deslocamento e atraso | 🟡 |
| Dimensionamento de atendentes | Equipe mínima para um nível de serviço alvo | 🟡 |

### 2.9 Energia e sustentabilidade

| Modelo | O que responde | Status |
|---|---|---|
| Mix de geração de energia | Quanto usar de solar, eólica, rede ou gerador para minimizar custo | 🟡 |
| Dimensionamento de painéis e bateria | Tamanho do sistema solar e da bateria para um perfil de consumo | 🟡 |
| Gestão de carga em horário de pico | Quais cargas deslocar para reduzir custo de energia | 🟡 |

### 2.10 Agricultura, engenharia e manutenção

| Modelo | O que responde | Status |
|---|---|---|
| Planejamento de safra | Quanto plantar de cada cultura com área, água e capital limitados | 🟡 |
| Formulação de ração com vários nutrientes | Dieta de custo mínimo com exigências e limites por ingrediente | 🟡 |
| Periodicidade de manutenção preventiva | Intervalo que equilibra custo de manutenção e risco de falha | 🟡 |
| Dosagem de produtos químicos | Menor custo atendendo eficiência e limites de segurança | 🟡 |

### 2.11 Modo avançado (sem receita pronta)

| Recurso | O que resolve | Status |
|---|---|---|
| Fórmulas livres com TAGs | Qualquer modelo personalizado descrito pelo usuário | ✅ |
| Programação linear e não linear global | Objetivos e restrições gerais das bibliotecas | ✅ |
| Variáveis inteiras e mistas | Decisões discretas, contagens e escolhas | ✅ |
| Provas de otimalidade por Branch & Bound intervalar | Comprovação de que não existe resultado melhor dentro da tolerância | ✅ |

## 3. Ordem sugerida de implementação dos próximos lotes

1. **Lote 2 — decisões de negócio mais pedidas:** mix com vários produtos, transporte origem-destino, seleção de projetos com orçamento (variáveis binárias), distribuição de verba entre canais e escala de turnos.
2. **Lote 3 — planejamento e logística:** roteirização de entregas, localização de centro de distribuição, planejamento agregado de produção e compra com desconto por faixa.
3. **Lote 4 — especializados:** carteira de investimentos, energia solar/bateria, ração com vários nutrientes, corte de estoque e sequenciamento.

Observação: modelos com variáveis binárias, função objetivo em faixas (descontos), risco/finanças ou roteirização podem exigir melhorias no motor atual (por exemplo, suporte explícito a variáveis 0/1 e mais estratégias de busca). Cada modelo novo deve vir com:

- campos amigáveis e unidades;
- validações com mensagens em linguagem simples;
- fórmula gerada e explicação didática do resultado;
- testes automatizados com um caso de referência.
