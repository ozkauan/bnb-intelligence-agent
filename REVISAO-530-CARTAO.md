# Novo cartão de PnL

Atualizado em 02/01/2027. Pedido pelo Kauan em 02/01/2027: nove itens, com duas imagens de referência aprovadas. Base: PR 66 (`31cecf4`). Entra nele para formar o candidato da build 530. **Merge, publicação e instalação dependem da autorização expressa do Kauan.**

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
- **Desconhecido é `ND`.** Uma carteira que não pôde ser lida, ou uma posição sem preço, deixa o total sem número, e o cartão diz qual faltou.
- Uma posição em quarentena nas redes novas conta como perda, como na tela, e o cartão avisa.

## 3. Moeda de apresentação

O registro é sempre em US$, e nem o resultado nem o percentual mudam. Ao escolher outra moeda, **uma única cotação**, a do fechamento da operação ou do fim do período, converte todos os valores. Para o que está aberto, vale a do momento do clique. O cartão escreve a cotação usada, a fonte e a hora.

| Moeda | Fonte | Regra |
|---|---|---|
| BNB, SOL, ETH | Candles públicos de 1 minuto da Binance, par com USDT | Abertura do minuto da operação. Nunca um minuto posterior |
| R$ | PTAX de venda do Banco Central | O último boletim antes da operação. Em fim de semana ou feriado, o do dia útil anterior |

Sem cotação que prove o momento, o cartão continua em US$ e o editor diz o motivo. A consulta só existe quando a pessoa escolhe outra moeda, leva apenas o par e a data, e não usa a cota das fontes do motor. O par é em USDT, tratado como dólar: a diferença costuma ser de frações de um por cento, mas não é zero.

## 4. Privacidade

- Com os valores ocultos, o arquivo é **idêntico byte a byte** para qualquer valor ou moeda, nos três formatos. O percentual e o número de operações continuam visíveis.
- O PNG só tem a imagem: sem data, programa, pasta ou nome de usuário. O MP4 também não leva pasta nem nome.
- `PAPER MODE` e `RESULTADO SIMULADO` aparecem ao lado do resultado e no rodapé, desenhados por último. Nenhuma opção muda ou cobre o rodapé.

## 5. Testes

@@TESTES@@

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
- Não testado: o computador do Kauan, monitores com escalas misturadas, vídeos longos ou HEVC.
