# Revisão da build 524, parte 2: compartilhamento de PNL

Base: branch `claude/524a-portfolio` (PR 9), que já inclui a build 522 (PR 13). Item 7 do pedido de 27/12/2026. Não muda o número da build, a coorte nem nenhuma regra do motor.

> **Não mesclar sozinho.** Todo merge na `main` dispara a publicação. Este PR deve entrar junto com os demais da 524, depois da 522 e com autorização do Kauan.

## O que faz

A palavra **Compartilhar** aparece em cada posição aberta, em cada posição encerrada e em cada venda final do histórico. Ela abre o editor do cartão.

| Pedido | Como ficou |
|---|---|
| Imagem ou vídeo de fundo | Arquivo do computador, com escurecimento e escolha da parte visível |
| Pré-visualização | A mesma rotina que gera o arquivo, com os primeiros 5 segundos do vídeo em movimento |
| Nome e imagem do token | A imagem publicada na DEX Screener ou, sem ela, as iniciais |
| Comprado, vendido, resultado líquido, retorno, transações, duração | Lidos do registro. Não existe campo para digitar |
| Cores e posição | Quatro temas, seis cores livres, nove posições ou arrastar o bloco |
| Ocultar valores | Tira todos os valores em dinheiro e deixa o percentual |
| PNG e MP4 | PNG em tamanho cheio. MP4 H.264, 30 quadros por segundo, de 5, 10 ou 15 segundos, sem som |
| Formatos | 1080 × 1920, 1080 × 1080 e 1920 × 1080 |

## PAPER MODE

A faixa fica na base da imagem inteira e se repete ao lado do resultado. É desenhada por último, com cor, tamanho e lugar fixos, e está em todos os quadros do vídeo desde o primeiro. O arquivo de estilo não tem opção para desligá-la. O nome do arquivo também começa por `pnl-paper`.

Um editor de imagens externo ainda consegue cortar ou cobrir a marca. Nenhum programa impede isso.

## De onde vêm os números

- Posição encerrada: resultado registrado pelo motor, conferido com as operações.
- Posição aberta: vendas parciais mais a saída estimada da carteira, com o aviso "resultado estimado" e a hora. Sem preço confirmado há menos de 15 segundos, o resultado é `ND`.
- Compra ou encerramento sem registro: `ND`, nunca zero.

## Vídeo sem dependência nova

O atualizador instalado compila um arquivo só, com referências fixas. O MP4 usa o Media Foundation, que já faz parte do Windows. Nada é baixado.

- As edições N do Windows não têm esse recurso. O programa explica isso e o PNG continua funcionando.
- Vídeos de fundo dependem dos formatos que o Windows abre. MP4 com H.264 é o recomendado.
- A exportação roda fora da interface e pode ser cancelada. Um arquivo anterior com o mesmo nome só é trocado quando o novo está completo.

## Testes

| Teste | Resultado |
|---|---|
| Suíte completa no Linux | Nenhuma falha |
| Decisões comparadas com a 521, antes de juntar a 522 | 84.076 linhas idênticas |
| Cartão de uma operação feita pelo próprio motor | Igual à variação do caixa |
| Todas as opções nos extremos, nos três formatos | Faixa PAPER MODE idêntica, ponto a ponto |
| Valores ocultos | Nenhum valor em dinheiro em nenhum texto |
| Estilo quebrado, imagem inválida, vazia ou ausente, falha do vídeo | Mensagem clara, sem arquivo pela metade |
| MP4 em um Windows real (servidor de testes do GitHub, sem placa de vídeo) | Gravou e leu de volta 150 quadros de 1080 × 1080 em 16,1 s, 313 KB. A faixa PAPER MODE está nos quadros lidos (diferença média de 3 em 255). Três formatos, vídeo girado, repetição, cancelamento e arquivo inválido conferidos |

## Limites

- **Só dados fictícios até aqui.** Nenhum cartão foi gerado com uma operação real do Kauan.
- O MP4 não tem som, nem mesmo o do vídeo de fundo.
- A imagem do token vem com 96 pixels, então fica um pouco suave no cartão.
- A janela de escolha de cor e a de arquivos são as do próprio Windows, com aparência clara.
- Vídeos longos, HEVC e arquivos de celulares variados não foram testados.

## Reteste pedido na revisão do ChatGPT (27/12/2026)

Nenhum defeito encontrado no portfólio nem no cartão. Os testes novos estão em “524 cartao arquivo final”.

| Pedido | Verificação | Resultado |
|---|---|---|
| Venda parcial | Compra, parcial e venda feitas pelo motor | Aberta: igual ao caixa mais a saída estimada. Encerrada: igual à variação do caixa |
| Carteira exibida e troca de carteira | O mesmo token em duas carteiras, ida e volta | Cartão, lista e desempenho seguem a carteira da tela. Trocar a carteira com o editor aberto não muda o arquivo |
| PAPER MODE no arquivo salvo | Faixa lida do PNG gravado, três formatos, com e sem valores | Idêntica, ponto a ponto |
| Valores ocultos no arquivo final | Dois resultados com o mesmo retorno e valores 1.234 vezes diferentes | Arquivos iguais, byte a byte, e o mesmo nome. Com valores visíveis, são diferentes |
