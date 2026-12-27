# Build 523: inteligência social e narrativas

Documento de entrega para revisão independente. Base: `main` na build 521 (`1256e5a`). Continua somente paper trading.

**Mesclar este PR na `main` pode publicar para os usuários.** Ele fica aberto até o Kauan autorizar. O número da build e o `release-version.txt` não foram alterados aqui: precisam ser definidos antes de publicar, depois da 522.

**Limitação principal: nada foi testado com o J7 Tracker real.** Não existe acesso autorizado, então nenhuma conta foi criada e nenhuma conexão com o J7 foi feita. O formato dos eventos segue a documentação pública, e os testes usam um servidor simulado no próprio computador.

## 1. O que muda para o agente

Nada nas decisões. O motor, as carteiras, as filas e o Shadow do agente não leem nenhum dado social. Prova: `Testes.exe --decisoes` na base e nesta versão gerou arquivos idênticos (12.000 tokens em 4 carteiras, 1.954 operações).

A nota "Narrativa" antiga, por nome e volume, continua igual e continua sendo a única usada pelo setup Narrativa.

## 2. J7 Tracker: custo, dependência e autenticação

Consultado em 26/12/2026.

| Ponto | Situação | Fonte |
|---|---|---|
| Preço do feed | A documentação não informa. Terceiros dizem que o feed comum é gratuito. Os termos avisam que alguns recursos são pagos | [concorrente](https://xanguard.tech/blog/j7tracker-alternative/), [corretora](https://www.btcc.com/en-US/academy/crypto-platform/review/j7-tracker-review), [termos](https://j7tracker.io/terms) |
| Contas do X escolhidas pelo usuário | Exigem 15 ou mais lançamentos de tokens, ou vagas compradas. **Não usado** | [accounts](https://docs.j7tracker.io/docs/accounts) |
| Conta | Emitida pelo servidor do J7 no Discord. Os termos exigem 18 anos ou mais | [about](https://j7tracker.io/about), [termos](https://j7tracker.io/terms) |
| Código de acesso (JWT) | Vale 12 horas | [feed](https://docs.j7tracker.io/docs/feed) |
| Uso automático | Permitido só pela API documentada, que é a usada aqui | [termos](https://j7tracker.io/terms) |
| Limites | 10 conexões por usuário na tabela (um comentário na mesma página diz 5), 15 mensagens por segundo. O programa abre uma | [errors](https://docs.j7tracker.io/docs/errors) |

**Risco do código de acesso.** O mesmo JWT é aceito pela API de lançamento de tokens do J7. A documentação não descreve um código só de leitura. Por isso:

- ele é digitado em campo oculto, fica só na memória e some ao fechar o programa;
- não vai para endereço, registro, diagnóstico nem arquivo (há teste que procura o código em todos os arquivos gravados);
- a tela recomenda uma conta sem carteiras cadastradas;
- o cliente envia apenas o login e a resposta ao ping. Um teste confere todas as mensagens enviadas.

**Renovação automática não implementada.** A documentação oferece uma renovação por 30 dias, com um segundo segredo guardado em cookie, que muda a cada uso. Seria preciso gravar esse segredo no computador. É uma decisão do Kauan, e só faz sentido depois do primeiro teste real. Sem ela, é preciso colar um código novo a cada 12 horas.

**Sem dependência nova.** A conexão usa `System.Net.WebSockets`, que já faz parte do `System.dll` referenciado pelos atualizadores instalados. Exige Windows 8 ou mais novo; em versões anteriores a tela explica e o resto do programa continua.

## 3. O que foi feito

| Pedido | Onde | Como |
|---|---|---|
| Tempo real, reconexão, indisponibilidade | `src/87` | Alterna os dois servidores. Espera de 2 s a 5 min, com variação. Não insiste quando o código é recusado. Detecta conexão muda e J7 sem receber do X |
| Deduplicação de publicações e atualizações | `src/85` | Uma publicação por identificador. Atualização completa campos e nunca apaga valor com vazio |
| Registro de quando cada dado chegou | `src/85` | Diário local em `social/`, só com acréscimo. A hora de recebimento manda; a de publicação é informativa |
| Narrativas emergentes e crescimento | `src/86` | Termos usados nas mesmas publicações formam um assunto. Janelas de 5, 15 e 60 minutos |
| Estágios | `src/86` | Emergente, Acelerando, Consolidada, Saturada e Decadente |
| Spam e engajamento artificial | `src/86` | Texto igual em 3 ou mais contas, conta que se repete, lista de tokens, curtidas acima das visualizações |
| Originais e cópias | `src/86` | Contrato citado primeiro e pool mais antigo. Sinais contrários ficam "Indeterminado" |
| Acontecimentos e influenciadores | `src/86` | Conta grande que cita contrato ou abre assunto, seguiu, mudou perfil, apagou publicação |
| Cruzamento com a BNB Chain | `src/86`, `src/88` | Liquidez, idade do pool, volume e compras contra vendas do radar. Holders, bundles e carteiras não entram |
| Histórico por narrativa | `src/88` | Estudo de preço em 5, 15, 30, 60 e 120 minutos, com custos, e um controle por estudo |
| Telas | `src/89` | Quatro abas novas em Narrativas |

![Aba Social com dados fictícios](docs/interface/41-social.png)

Outras telas, também com dados fictícios: [contas e eventos](docs/interface/43-social-contas.png), [desempenho](docs/interface/44-social-desempenho.png) e [conexão](docs/interface/45-social-conexao.png).

### Estágios, versão S1

Contam autores diferentes, sem repostagens e sem publicações suspeitas. A ordem abaixo é a ordem da verificação.

| Resultado | Regra |
|---|---|
| Indeterminada | A fonte ficou fora em parte da última hora |
| Sem amostra | Nunca passou de 2 autores em uma hora |
| Decadente | Autores na última hora até 50% do pico, sem alta nos últimos 15 min |
| Acelerando | 3 ou mais autores em 15 min, 1,5 vez os 15 anteriores, com mais de 30 min de vida |
| Emergente | Até 60 min desde a primeira publicação |
| Saturada | Mais de 3 h, sem crescimento, e muita repetição ou abaixo de 80% de um pico de 10 ou mais |
| Consolidada | Os demais casos |

**Os limites são um ponto de partida, não foram ajustados a nenhum resultado.** Mudar qualquer um exige trocar a versão, para não misturar amostras.

### Uso do futuro

O estado é montado só aplicando itens na ordem em que chegaram. Aplicar os itens recebidos até T produz exatamente o que o programa sabia em T. Um teste compara as duas formas em 8 momentos de 4 sequências sorteadas, com atrasos, atualizações, exclusões e quedas.

Um contrato que aparece em uma atualização vale da hora da atualização, não da publicação original.

### Controle

Cada estudo social inicia outro, com um token sem narrativa, de market cap entre um terço e o triplo, no mesmo momento. Sem isso, uma alta geral do mercado pareceria mérito da narrativa. Abaixo de 30 resultados líquidos, a tela mostra "Amostra insuficiente".

## 4. Registros para as próximas builds

`social_tokens.csv`, no diagnóstico: uma linha nova a cada mudança, nunca sobrescrita.

`data_utc, sessao, conhecido_utc, ca, versao, narrativa, estagio, qualidade, evidencia, contrato_citado, papel, autores_15m, autores_60m, lacuna`

Para saber o que valia em uma entrada, use a última linha do contrato com `data_utc` até a hora da entrada. `Sem vinculo` encerra a ligação. Uma sessão nova recomeça o estado: não aproveite linhas de outra sessão.

Também há `social_narratives.csv` e `social_studies.csv`. **O texto das publicações e as contas ficam só no computador**, fora do diagnóstico. O nome do assunto, formado por um termo das publicações, aparece.

## 5. Testes

Todos com dados simulados, no Linux com Mono. A verificação do PR repete tudo no Windows.

| Grupo | Verificações | Cobre |
|---|---|---|
| Leitura dos eventos | 89 | Formatos documentados e conteúdo inválido |
| Memória e repetições | 13 | Atualização, exclusão, ordem trocada, limite de memória |
| Sem uso do futuro | 97 | Reconstrução em qualquer momento |
| Termos | 7 | Tickers, hashtags, contratos, chinês |
| Estágios | 17 | Ciclo completo, lacunas, amostra pequena |
| Engajamento artificial | 8 | Cópias e casos que não podem ser acusados |
| Originais e cópias | 11 | Sinais a favor, contrários e ausentes |
| Registro local | 9 | Linha cortada, limite de espaço, disco com falha |
| Conexão simulada | 43 | Queda, 503, silêncio, recusa, código expirado, excesso de conexões |
| Programa | 32 | Caminho completo, reinício, sigilo do código, carteiras intactas |
| Volume | 1 | 8.000 publicações e 1.000 tokens |

As suítes anteriores também passaram: 521 (267.861 verificações), interface (7.866) e as demais (9.360).

**Desempenho:** com 8.000 publicações e 1.000 tokens, a avaliação levou 0,3 s fora da tela, a cada 30 s. Medido neste ambiente, não no computador do Kauan.

## 6. Limites

- **Sem teste real.** O primeiro acesso autorizado pode mostrar diferenças de formato. Eventos desconhecidos são contados na aba Conexão J7.
- **O J7 mostra só as contas que ele acompanha**, não o X inteiro. "Menções" e "autores" valem para esse grupo.
- **Imagens e vídeos não são lidos.** Uma narrativa que nasce de uma foto só aparece quando alguém escreve sobre ela.
- **Idade das contas e engajamento comprado** não são informados pela fonte. A ausência de sinal não prova que é orgânico.
- **Chinês sem espaços:** só são reconhecidos trechos curtos, entre aspas, hashtags e nomes de tokens no radar.
- **Contrato citado não informa a rede.** Fora do radar, ele fica como "Indeterminado".
- **Idade é a do pool**, não a do contrato.
- **Sem J7, só o RSS entra.** Uma única fonte de notícias não forma narrativa, então não há estágio nem estudo.
- **Preço:** `Token.Seen` é a hora de recebimento da cotação. Os estudos herdam essa limitação, tratada na 522.
- **Consultas extras:** só há consulta de preço quando existe estudo ativo, no máximo a cada 30 s.

## 7. Onde a revisão ajuda mais

1. As regras dos estágios e a ordem entre elas.
2. O agrupamento de termos: Jaccard de 50% pode juntar ou separar assuntos demais com dados reais.
3. A escolha do controle por market cap.
4. O tratamento do código de acesso em `src/87` e `src/89`.
