# Novo cartão de PnL

Atualizado em 02/01/2027. Pedido pelo Kauan em 02/01/2027: nove itens, com duas imagens de referência aprovadas. Base: PR 66 (`31cecf4`). Entra nele para formar o candidato da build 530. **O Kauan aprovou o visual e autorizou a publicação em 02/01/2027.** A entrega está em [REVISAO-530](REVISAO-530.md).

Só a camada visual muda. Motor, estratégias, risco, contabilidade e o ciclo de Solana e Ethereum não foram tocados.

## 1. O que mudou

| Pedido | Como ficou |
|---|---|
| Cartão | Modelo ZIKAO: resultado em destaque, Lucro, Prejuízo ou Empate por escrito, token à esquerda, logo Vigília 06 original à direita, rede, ondas em quatro tons, colunas e rodapé com separador diagonal |
| Editor | Prévia grande à esquerda, opções à direita, seletores segmentados e miniaturas das paletas. O que é usado pouco fica em Configurações avançadas |
| Formatos | Vertical, Quadrado e Horizontal, cada um com composição própria |
| Paletas | Preto e laranja ZIKAO, Laranja intenso, Roxo e vinho, Verde e turquesa. Cada tom e cada cor pode ser trocado |
| Preservado | Fundo por imagem e por vídeo, enquadramento, posição (arrastando ou pelos nove pontos), valores ocultos, preferências, Copiar, PNG, MP4 com o áudio e a duração do vídeo |
| Quem já usava o cartão | Continua com o visual salvo. O botão "Aplicar novo visual" troca e leva as escolhas. Em avançadas dá para voltar ao clássico, que guarda o que tinha |
| Moedas | US$, R$, BNB, SOL e ETH |
| Tipos | Posição aberta ou encerrada, nas três redes. Totais do dia, da semana, do mês e gerais, por carteira, por rede e das três redes juntas |

Comandos novos: "Compartilhar" em cada posição e em cada venda final de Solana e Ethereum, e "Compartilhar resultado" no Portfólio das redes.

## 2. De onde vêm os números

- **Os mesmos das telas.** Uma operação usa o registro da venda. Um total usa as mesmas somas do Portfólio e das páginas das redes. Nenhuma conta nova decide resultado.
- **Dia, semana e mês** mostram só o resultado realizado, porque não existe registro de quanto valiam as posições abertas em cada dia. "Geral" soma o que está aberto agora.
- **Percentual de um total:** sobre o capital inicial das carteiras somadas. Não aparece com filtro de motor ou de estratégia, nem quando o capital de uma carteira não está comprovado. Nesse caso, o destaque é o valor.
- **Desconhecido é `ND`.** Uma carteira que não pôde ser lida, ou uma posição sem preço recente, deixa o total sem número, e o cartão diz em qual carteira, mesmo com as datas desligadas. Sem uma das carteiras, acertos e operações também ficam `ND`.
- **Posição aberta:** só com preço recente, de até 15 s na BNB e 60 s nas redes novas, a mesma regra de cada carteira. Nas redes novas, a hora escrita é a do preço.
- Uma posição em quarentena nas redes novas conta como perda, como na tela, e o cartão avisa.

## 3. Moeda de apresentação

O registro é sempre em US$, e nem o resultado nem o percentual mudam. Ao escolher outra moeda, **uma única cotação**, a do fechamento da operação ou do fim do período, converte todos os valores. Para o que está aberto, vale a do momento do clique. O cartão escreve que o registro é em US$, a cotação usada, a fonte e a hora, nos dois modelos e mesmo com as datas desligadas.

| Moeda | Fonte | Regra |
|---|---|---|
| BNB, SOL, ETH | Candles públicos de 1 minuto da Binance, par com USDT | Abertura do minuto da operação. Nunca um minuto posterior |
| R$ | PTAX de venda do Banco Central | O último boletim antes da operação. Em fim de semana ou feriado, o do dia útil anterior |

Sem cotação que prove o momento, o cartão continua em US$ e o editor diz o motivo. **São duas fontes novas de consulta**, `data-api.binance.vision` e `olinda.bcb.gov.br`, sem chave e sem custo. Elas só são usadas com outra moeda escolhida: na hora da escolha e, como a moeda fica guardada, em cada abertura do editor depois disso. A consulta leva apenas o par e a data, e fica fora do limitador do motor. O par é em USDT, tratado como dólar: a diferença costuma ser de frações de um por cento, mas não é zero.

## 4. Privacidade

- Com os valores ocultos, o arquivo é **idêntico byte a byte** para qualquer valor ou moeda, nos três formatos. O percentual e o número de operações continuam visíveis.
- O PNG só tem a imagem: sem data, programa, pasta ou nome de usuário. O MP4 também não leva pasta nem nome.
- `PAPER MODE` e `RESULTADO SIMULADO` aparecem ao lado do resultado e no rodapé, desenhados por último. Nenhuma opção muda ou cobre o rodapé.

## 5. Testes

| Teste | Resultado |
|---|---|
| Suíte completa no Linux | 389.954 verificações, nenhuma falha, antes das correções da revisão. Depois delas, só os grupos afetados, e a suíte inteira no Windows |
| Suíte completa no Windows, atualizador e decisões com e sem os estudos | Nas verificações do PR 66, no commit integrado |
| Textos, positivo, negativo, zero, perda total, valores enormes, nome longo, caracteres asiáticos, sem resultado | Conferidos nos três formatos. Nada sai das margens, encosta no logo ou chega ao rodapé. Nome longo termina em reticências, e um valor nunca é cortado |
| Referências | O número e o selo do cartão quadrado ficam no lugar das imagens aprovadas, com até 24 pixels de tolerância em 1.080, e a comparação lado a lado foi feita |
| MP4 em um Windows real, três formatos | Gravado e lido de volta. Duração igual à do vídeo de fundo, resultado em todos os quadros lidos, rodapé com diferença média de 2,9 em 255 |
| Cotações nas fontes reais, no Windows | As quatro moedas responderam para 25/12/2026 e para o momento do teste |
| Moeda: resposta do futuro, velha, quebrada ou ausente, e duas escolhas seguidas | O cartão fica em US$ ou com a última escolha. O registro não muda |
| Totais | Iguais aos das telas. A soma dos dias, das semanas ou dos meses é o realizado |
| Prévia e arquivo | Iguais ponto a ponto em cada formato, período, fundo e modelo testado |
| Editor de 1.366 × 768 a 2.560 × 1.440, de 100% a 150% | Cabe, sem texto nem botão cortado |
| Estilo antigo | Abre igual. Aplicar o novo leva as escolhas, e uma cor mudada depois não se perde ao repetir |

Defeito encontrado e corrigido nesta rodada: no Windows, a camada escura atrás do editor era aberta desativada, o que o sistema recusa, e o editor não abriria. O teste agora passa pelo mesmo caminho dos botões.

A primeira revisão independente, feita pelo Claude sobre `83ea2f4`, achou quatro defeitos, todos confirmados e corrigidos, com o teste `530 cartao revisao`:

| Defeito | Causa | Correção |
|---|---|---|
| Posição aberta nas redes novas com preço de 30 minutos aparecia como atual | O cartão não olhava a idade do preço | Mais de 60 s é `ND`, e a hora é a do preço |
| Mesmo token nas duas carteiras de Ethereum abria o cartão da primeira. A carteira anterior vazia ficava fora do capital somado | A linha levava só o token | A linha leva a carteira e a posição. A base é a da tela |
| Com uma carteira sem leitura, acertos e operações pareciam completos, e o aviso sumia com as datas desligadas | Contagens parciais e aviso preso à linha das datas | `ND` e aviso sempre visível |
| No modelo clássico, outra moeda podia sair sem a cotação e sem dizer que o registro é em US$ | A nota dependia das datas | Linha própria, a mesma do modelo ZIKAO |

## 6. Prova de que é só visual

- Arquivos alterados do programa: `93-*` e `94-*` (cartão e editor), `48-JanelaPortfolio.cs`, `51-UiIcones.cs` e `307-JanelaVisao.cs` (telas), e o hash dos estudos em `40-Compatibilidade.cs`, porque `307` faz parte desse grupo.
- O hash da decisão (`09f173ac4c653056`) e o da validação (`18823eeb06489e39`) são os mesmos do PR 66. A coorte não muda.
- `--decisoes`: 84.076 linhas idênticas às da base e às da 529.
- O desenho clássico é idêntico ao anterior, ponto a ponto, em 180 cartões.

Por isso o teste de seis horas do PR 66 não foi repetido.

## 7. Limites

- As capturas usam dados fictícios. Nenhum cartão foi feito com uma operação real do Kauan.
- A fonte do cartão é a Geist (licença OFL), com os caracteres latinos. Outros alfabetos usam as fontes do Windows.
- Um editor de imagens externo ainda consegue cortar a marca de simulação.
- O MP4 só existe no Windows e não funciona nas edições N.
- Os cantos arredondados da janela do editor são feitos pelo Windows 11. O Windows do servidor de testes não os desenha, então as capturas mostram a janela com cantos retos. Os controles e a prévia já aparecem arredondados.
- Não testado: o computador do Kauan, monitores com escalas misturadas, vídeos longos ou HEVC.
