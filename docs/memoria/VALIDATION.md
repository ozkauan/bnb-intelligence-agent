# Validação e compatibilidade entre versões

Atualizado em 31/12/2026. Diz o que conta como validado e quando uma versão nova exige começar de novo.

## Três perguntas diferentes

| Pergunta | Critério | Onde |
|---|---|---|
| O programa é estável? | 72 horas **seguidas** com todos os serviços funcionando | Abaixo |
| As regras foram observadas tempo suficiente? | 72 horas **somadas** na mesma coorte, só com os serviços funcionando (a partir da 526) | Abaixo |
| As regras dão resultado? | Amostra grande na mesma coorte, com período separado para validar | [EXPERIMENTS](EXPERIMENTS.md) e [ROADMAP](../../ROADMAP.md#critérios-antes-de-sequer-discutir-dinheiro-real) |
| O código faz o que diz? | Suíte do Windows e decisões idênticas quando nada deveria mudar | [ARCHITECTURE](ARCHITECTURE.md#testes) |

Uma não prova a outra. Nenhuma build concluiu as 72 horas até a data deste documento.

## Regra até a 525

- A contagem é de 72 horas **seguidas** da **mesma build**. Qualquer build nova recomeça, mesmo que só mude a tela.
- Os limites que interrompem estão em [DECISIONS](DECISIONS.md#prazos-da-validação-de-72-horas). Compra ou venda não é exigida.
- Computador desligado ou programa fechado não conta como observação.
- Uma validação interrompida nunca é chamada de concluída.

## Dois indicadores, decididos pelo Kauan em 27/12/2026

| Indicador | O que conta | O que sobrevive |
|---|---|---|
| Observação acumulada | Soma do tempo com os serviços funcionando, por coorte | Fechamento, reinício, computador desligado e atualização compatível |
| Estabilidade seguida | Trecho sem interrupção | Só atualização compatível, com fechamento normal e até 30 min |

Aparecem sempre separados. Um nunca completa o outro, e nenhum prova rentabilidade. Tempo não passa entre coortes incompatíveis.

## Continuidade entre versões

**Situação: publicada na 526.** Feita no [PR 23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23), pedida pelo Kauan em 27/12/2026. A regra acima vale só enquanto a 525 estiver em uso.

O pedido separa seis coisas: histórico total, sessão, build, motor, coorte de validação e período de fato observado. A mudança de número da build, sozinha, deixa de recomeçar a contagem.

| A mudança afeta | Efeito pedido |
|---|---|
| Só telas, cores, cartões, áudio, vídeo, documentos ou exportação que não altera os dados | Pode continuar a coorte |
| Estratégia, entrada, saída, stop, alvo, tamanho, risco, critérios, cálculo financeiro, cotação usada em decisão ou motor | Avaliação de compatibilidade ou coorte nova |
| Há dúvida | Preserva o histórico e abre coorte nova, com a justificativa |

O nome da versão e a descrição do commit não provam equivalência.

### Como o PR 23 decide (regra 1, `e235f87`)

- **Coorte** é o conjunto de decisões tomadas com o mesmo motor, o mesmo código de decisão e os mesmos parâmetros, em qualquer número de builds.
- Cada parte do código (decisão, contagem da validação e estudos) tem um hash calculado dos arquivos de `src/`. Um teste falha se um arquivo mudar e a tabela não.

| O que mudou | Resultado |
|---|---|
| Motor ou parâmetros | Coorte nova |
| Código de decisão | Coorte nova, salvo prova registrada em `Proofs` com a evidência |
| Só a contagem da validação | Mesma coorte, e o tempo válido recomeça |
| Só estudos ou telas | Mesma coorte, e a contagem continua. Estudos mudados não se comparam com os anteriores |
| Falta registro da versão anterior | Coorte nova |

**O tempo na atualização:** a contagem continua sendo de 72 horas seguidas.

- Atualização compatível, com o programa fechado normalmente e reaberto em até 30 minutos: a contagem pausa e continua. O tempo fechado não conta.
- Acima de 30 minutos, depois de uma queda ou sem prova de compatibilidade: o trecho termina.
- Salto do relógio do Windows acima de 30 s: o trecho termina. O tempo observado vem de um contador que o relógio não altera.

Um trecho salvo em pausa é conferido de novo a cada abertura: encerramento, build de origem, coorte, parâmetros, relógio e prazo. O trecho da 525 só é aproveitado se os registros dela provarem os mesmos parâmetros desde o início.

Na primeira atualização a partir da 525, a versão anterior é lida dos registros dela. Isso foi testado com dados fictícios, não na máquina do Kauan.

**Ao juntar branches,** os hashes mudam. Rode `Testes.exe --contrato`, grave os valores do código juntado e refaça as provas, porque cada uma vale só para dois hashes exatos. Todo arquivo novo em `src/` precisa de uma parte.

## Como provar que uma versão é compatível

1. Compare os arquivos alterados. Mudança em regra, cálculo ou cotação exige análise, mesmo que pareça pequena. O mapa está em [ARCHITECTURE](ARCHITECTURE.md#mapa-do-código).
2. Rode `Testes.exe --decisoes saida.txt` nas duas versões e compare os arquivos inteiros. Eles precisam ser idênticos.
3. Rode a suíte completa no Windows.
4. Registre a conclusão em [BUILDS](BUILDS.md) e no PR.

**Limite:** `--decisoes` usa entradas fixas. Ele não prova que a cotação chega no mesmo instante, então mudanças em rede, relógio ou agendamento precisam de teste próprio.

5. Para estudos, rode também `Testes.exe --decisoes-estudos`. Ele repete a comparação com todos os estudos ligados e uma cadeia simulada que mente e cai. A verificação do pull request falha se houver diferença.

**Rodada P0:** `13`, `14` e `15` mudaram, então o hash de decisão passou de `e40193a7311eaaef` para `10463bed6ef8e08c`. Há prova registrada a partir da 525 e da 526, e a coorte e as 72 horas continuam. A única diferença é que uma recusa definitiva de RPC chega cerca de 1,4 s antes.

### Rodada P1.1

Publicada na 529, com a interface ZIKAO. O hash de decisão da rodada era `a1e2ab0af3f1c33d` e passou a `e124a26040754603` com a interface. Há prova registrada a partir da 525, da 526, da 527 e da 528, que tem o mesmo hash da 527: com as opções do motor desligadas, a coorte e as 72 horas continuam.

- **Opções do motor** (`filas_saida`, `scanner_corrigido`): cada combinação é uma coorte, com o seu tempo. Desligar volta à coorte anterior.
- **Voltar para uma versão antiga** que não conhece a prova do código novo abre a coorte do código dela, e as 72 horas seguidas recomeçam. O tempo já somado fica guardado na coorte de origem.
- `--decisoes` não prova o instante da cotação. Por isso as filas e o scanner têm testes próprios, que rodam cada situação com e sem a opção.

## Amostras

- Resultados de motores diferentes não se somam. As coortes conhecidas estão em [BUILDS](BUILDS.md).
- Uma posição comprada em uma versão e vendida em outra continua sendo **uma** posição, com a origem de cada evento.
- Realizado, não realizado e hipotético (Shadow e laboratórios) ficam sempre separados.
- Retorno da carteira não é a soma dos percentuais das operações.
