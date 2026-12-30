# Rodada P1, frente C: diagnóstico individual e replay

30/12/2026. Situação: **em revisão**, sem merge, publicação ou número de build. Só leitura e exibição: nada daqui muda saldo, ordem, entrada de US$ 5 ou parâmetro.

## O que foi feito

O botão **Investigar operação** abre uma janela para qualquer operação, aberta ou encerrada. Ele está em Portfólio, Encerradas, Fichas, no menu da posição e no detalhe da operação. Funciona com a opção da rodada desligada, a partir dos registros que a versão atual já grava.

| Pedido | Onde aparece |
|---|---|
| Linha do tempo completa | Aba Linha do tempo, com a hora em que cada fato aconteceu, a hora em que o programa soube e o arquivo e a linha de origem |
| Informações na entrada, motivo da aprovação, estratégia e configuração, liquidez, volume e indicadores | Aba Entrada, com cada regra, valor, limite e situação |
| Preço de referência e simulado, custos e impacto | Abas Entrada e Caixa |
| Evolução, maior lucro e maior perda, motivo da saída, tempo de reação | Aba Posição e saída, com gráfico |
| PnL e movimentação do caixa | Aba Caixa, com tolerância de meio centavo |
| Causa comprovada, hipótese e indisponível | Aba Causas. O que falta tem lista própria, com o motivo |
| Análises contrafactuais | Aba E se |
| Replay | Barra no rodapé: ocultar o futuro, fato a fato, +10 s, +1 min e reproduzir |
| Exportar | ZIP individual (texto, JSON e três CSV) e pasta `operacoes` no diagnóstico contínuo |

| Arquivo | Conteúdo |
|---|---|
| `src/190-Investigacao.cs` | Modelo e leitura dos registros |
| `src/191-InvestigacaoAnalise.cs` | Caixa, reação, causas e comparações |
| `src/192-InvestigacaoReplay.cs` | Replay e documento exportado |
| `src/193-InvestigacaoRegistro.cs` | Arquivo das operações, limite de 100 MB, relatório |
| `src/195-JanelaInvestigacao.cs` | Janela e tela **Laboratório › Experimentos › Operações** |

A opção "Diagnóstico de cada operação" vem **desligada**. Ligada, guarda cada operação cerca de uma hora depois do fim, para continuar disponível quando os registros brutos saírem do disco. Sem ela, uma operação antiga cujos registros já não existem mostra só a ficha, e o resto como indisponível.

## Regras que a tela segue

- **Duas horas por fato.** O replay corta pela hora em que o programa **soube**, e não pela hora do fato. Um evento que chegou atrasado continua oculto até chegar.
- **O futuro não vaza.** Com ele oculto, todas as abas e o ZIP recebem só a cópia cortada. O teste muda tudo o que veio depois e exige o mesmo texto, byte a byte.
- **Contrafactual só depois do fim.** A aba E se fica vazia com o futuro oculto. O resultado não vai para `ReadingBoard`, base de aprendizado, registros nem exportação contínua. O ZIP individual leva, com aviso.
- **Primeiro, conferir a própria conta.** As regras são refeitas com os preços gravados. Se não chegarem à mesma saída, as comparações que dependem delas não aparecem.
- **Dado ausente é indisponível**, com o motivo. Nunca zero.

## Hipóteses e defeitos

| Item | Situação | Evidência | Limite |
|---|---|---|---|
| Os registros atuais bastam para reconstruir uma operação | **Confirmado em parte** | Nove operações reais da 521 lidas à parte. Todas têm linha do tempo, regras da entrada e caixa | Três têm tudo o que as comparações pedem. As outras não têm custo por parte ou configuração, e a tela diz isso |
| O PnL gravado difere do que passou pelo caixa | **Refutado nessas nove** | As nove reconciliam | Amostra pequena, de uma versão antiga |
| Refazer as regras chega à mesma saída | **Confirmado nas três com dados completos**, com diferença de US$ 0,0000 | Mesmo `ExitRules` do motor | Usa registros do próprio programa. Não é prova independente |
| As perdas além do stop vêm de demora do programa | **Refutado nos casos lidos** | Do conteúdo novo até a venda passaram menos de 2 s, e nenhum intervalo sem preço passou de 15 s. A queda já veio maior que o limite no conteúdo recebido | O DEX Screener não informa quando mediu o preço. A demora da fonte continua desconhecida |
| Um trailing disparou por uma cópia antiga | **Hipótese, um caso na 521** | O conteúdo que vendeu já tinha chegado antes do pico | Compatível com o defeito da cópia repetida, já corrigido no motor. A tela separa "Venda por uma cópia antiga" de demora |
| Outro stop, alvo ou prazo seria melhor | **Inconclusivo** | Uma operação não mostra isso, e a tela repete o aviso | Ver H5 em EXPERIMENTS |
| O relatório de uma opção desligada aparecia | **Defeito desta frente, corrigido** | O teste `p0 conjunto motor igual` da P0 falhou na suíte. O relatório agora só aparece com a opção ligada ou com operações guardadas | |
| No limite de 100 MB, a gravação parava sem avisar | **Defeito desta frente, corrigido** antes da entrega. O aviso agora depende do tamanho, e nada é apagado | `p1 operacao motor real` | |

**Estudos do Duet (24, 39 e 40).** Só o PDF da revisão estava acessível, sem os ZIPs originais. Foram usados como lista de requisitos, e nenhum código foi copiado.

## Contratos com outras frentes

Lidos dos registros, sem dependência de compilação. Sem eles, a tela mostra "indisponível".

- Frente A, `posicao_sem_preco`: causa de cada período sem preço confiável. `cotacao_duvida` aparece à parte.
- Frente D, `execucao_simulada`: diferença por parte. Mostra `motivo_ausencia` no lugar de zero e avisa quando a linha não confere com a carteira e não pode entrar em uma soma.

`tests/Interface.cs`, da integração, ganhou uma linha para as capturas da janela.

## Testes

- 10 grupos novos, `p1 operacao`, com 618 verificações: leitura, caixa, replay, futuro oculto, sem registro, retrospectiva, exportação, arquivo, motor real e janela. Usam uma operação inventada.
- Suíte inteira no Linux, com Mono: 340.119 verificações, 0 falhas, antes da correção do aviso de limite. Depois dela rodaram os grupos afetados. A suíte final completa é a do Windows, no PR.
- `--decisoes` e `--decisoes-estudos`: 84.076 linhas, iguais às da referência da infraestrutura (mesmas regras da 527).
- Hash da parte `decisao` igual: `10463bed6ef8e08c`. Só o hash `estudo` mudou, para `dab093010c7ad002`.

| Consumo | Medido no Linux |
|---|---|
| Tela, com a rodada toda ligada, em uma hora simulada | A frente somou menos de 1 ms em 10.260 momentos. Nenhuma operação aberta nessa medição |
| Abrir uma operação real | 0,2 a 1,9 s, em segundo plano. Cálculos: até 26 ms |
| Memória com nove operações guardadas | Até 6 MB no total do processo de medição |
| Disco | Cerca de 60 KB por operação. O limite de 100 MB dá perto de 1.700 operações. No limite, para de guardar e avisa |
| Consultas à rede | Nenhuma |
| Código | 98 KB. O total passa dos 2 MiB do atualizador antigo, como já ocorre na base da P1 |

## Limites

1. Não foi testado no computador do Kauan nem com a rede real.
2. As operações da 527 ainda não foram lidas. As reais usadas são da 521.
3. A hora em que a fonte mediu o preço não existe em nenhum registro.
4. Pico e pior momento são o que o programa leu, e não o que o mercado fez entre duas leituras.
5. Nas comparações com preço posterior à venda, há intervalos grandes entre cotações. A coluna Observação mostra o maior.
6. As contas de `execucao_simulada` e `posicao_sem_preco` foram testadas com linhas sintéticas. A prova com as frentes juntas é da integração.
