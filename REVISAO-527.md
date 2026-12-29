# Build 527

**Publicada em 29/12/2026**, pelo [PR 34](https://github.com/ozkauan/bnb-intelligence-agent/pull/34), com autorização do Kauan. Paper Mode. Base: `main` na build 526 (`76390c4`).

## 1. O que entra

A [rodada P0](REVISAO-RODADA-P0.md), aprovada pelo ChatGPT na terceira revisão, no commit `c0ea5a1`:

| Parte | Relatório | Como vem |
|---|---|---|
| Prevenção de rug pulls: liquidez, vendas reais e alerta de colapso | [REVISAO-RISCO-RUG](REVISAO-RISCO-RUG.md) | Desligada |
| Bundles, insiders, snipers, criadores e financiadores | [REVISAO-CARTEIRAS](REVISAO-CARTEIRAS.md) | Desligada |
| Acesso próprio à BNB Chain, horários e cobertura ampliada do Shadow | [REVISAO-ACESSO-CADEIA](REVISAO-ACESSO-CADEIA.md) | Desligado |
| Base de dados para aprendizado, sem treino | [REVISAO-APRENDIZADO](REVISAO-APRENDIZADO.md) | **Ligada**, sem consulta à rede |

**Não mudou:** motor V7.4, coorte, estratégias, stops, alvos, limites, parâmetros, entrada de US$ 5 e Paper Mode. `StrictBlocks` está desligado e sem opção na tela. O J7 segue desconectado.

**Única diferença que chega ao motor:** uma recusa definitiva da cadeia chega cerca de 1,4 s antes, porque deixou de ser repetida. O resultado é o mesmo.

## 2. Diferença para o commit aprovado

No programa, só o número da build, em `src/19-JanelaEstado.cs`. Fora dele, `release-version.txt` e documentos. Para conferir:

```bash
git diff c0ea5a1 -- src tests juntar.ps1 .github release-version.txt
```

## 3. Evidências

Repetidas depois da mudança do número:

| Prova | Resultado |
|---|---|
| Contrato de compatibilidade | Decisão `10463bed6ef8e08c`, contagem `18823eeb06489e39`, estudo `f700f3166a3e787c`. Iguais aos de `c0ea5a1` |
| Decisões contra a 526 | 84.076 linhas idênticas, de fábrica e com todos os estudos ligados |
| Suíte completa no Windows | O resultado do commit final fica na descrição do PR 34 |
| Tamanho do pacote | 2.022.905 bytes. O limite do atualizador instalado é 2.097.152, e sobram 74.247 |

**Migração.** O código publicado da 526 gravou uma pasta fictícia, com US$ 295 em caixa, uma posição aberta e 10 horas de trecho seguido. A 527 abriu cópias dela:

| Situação | Estabilidade seguida | Caixa, posição e histórico |
|---|---|---|
| 526 fechada normalmente | Continua com 10 h, na mesma coorte | Iguais |
| `ultima-execucao-v1.json` e a cópia ilegíveis | Continua com 10 h, na mesma coorte, pelo registro que a 526 deixou no histórico | Iguais |
| 527 encerrada à força | Recomeça. A observação acumulada continua | Iguais |
| Outros parâmetros | Recomeça em outra coorte | Iguais |
| **Volta da 527 para a 526** | Recomeça na 526. A observação acumulada continua | Iguais |

"Iguais" inclui o arquivo do histórico permanente: o que a 526 gravou continua no começo, byte a byte.

**Não testado:** atualização no computador do Kauan, consultas novas na rede real e o `Restaurar-versao.cmd` com a 527.

## 4. Como foi publicada

1. **Um único merge** (squash) do PR 34, com o código e o número 527.
2. Os PRs 29, 30, 31, 32 e 33 são encerrados sem merge. O commit final de cada um está contido no 34.
3. O workflow recusa número igual ou menor que o publicado. Se ele falhar, o canal continua na 526.

## 5. Como atualizar a 526

**O melhor momento é depois que a 526 concluir as 72 horas,** se estiver contando. A atualização deve preservar a contagem, mas isso só foi provado com dados fictícios.

1. Na 526, anote o saldo, as posições abertas e as horas da validação. Exporte o diagnóstico em **Diagnósticos**.
2. Não mude nenhum parâmetro. Feche pelo X da janela e espere fechar. Não use o Gerenciador de Tarefas nem reabra a 526. **A partir daqui você tem 30 minutos** para manter a contagem seguida.
3. **Backup:** aperte `Win+R`, abra `%LOCALAPPDATA%` e copie a pasta `BNBIntelligenceAgentV2` inteira para outro lugar.
4. Copie também a pasta do aplicativo, onde ficam `Agent.cs` e `BNB-Intelligence.exe`.
5. Abra o programa como sempre. O atualizador baixa, confere a assinatura, compila, testa e abre a 527. Se algo falhar, ele abre a 526.
6. Confira **BUILD 527**, o saldo e as posições. Em **Diagnósticos > Estabilidade**, confira as horas.
7. Ligue o Auto Paper, se usava. Ele sempre abre desligado.

Se passar dos 30 minutos ou houver uma queda, só a estabilidade seguida recomeça.

## 6. Como voltar à 526

1. Feche a 527 e copie a pasta de dados outra vez.
2. Execute `Restaurar-versao.cmd`, na pasta do aplicativo.
3. Confira **BUILD 526**, o saldo e as posições.

- As operações feitas na 527 são mantidas. A pasta `estudos-cadeia` fica guardada, sem uso.
- A contagem seguida recomeça. A observação acumulada continua.
- O atualizador não reinstala a 527. Uma correção sairia com número maior.
- Se o `Restaurar-versao.cmd` falhar, use a cópia do passo 4 da atualização. Ao abrir por ela, o atualizador pode instalar a 527 de novo, então desligue a internet antes.
- Só restaure a cópia da pasta de dados se uma carteira estiver errada. Isso apaga o que foi feito depois da cópia.

## 7. Como ligar os estudos aos poucos

Tudo fica em **Configurações › Estudos de segurança e dados**. Ligar ou desligar não muda a coorte nem as 72 horas, e nada ali compra, vende ou bloqueia.

| Etapa | O que ligar | O que conferir antes de seguir |
|---|---|---|
| 0. Primeiras 24 horas | Nada | O programa se comporta como a 526 |
| 1. Algumas horas | **Acesso experimental à BNB Chain** e **Auditoria da liquidez** | Em **Laboratório › Segurança e dados › Acesso à cadeia**: respostas, limites recebidos e atraso dos nós |
| 2. No mesmo dia | Nada novo | Alguns tokens à mão contra um explorador, em **Investigador › Risco e cadeia** |
| 3. Um dia | **Alerta de colapso de liquidez** e **Vendas efetivas** | Quantos casos ficam desconhecidos e se os alertas batem com o explorador |
| 4. Um dia ou mais | **Bundles, insiders e snipers** e **Criadores e financiadores** | Consumo da cota e tokens sem leitura |
| 5. Por último | **Cobertura ampliada do Shadow** | A sobra da cota do DEX Screener |

Exporte o diagnóstico antes da etapa 1 e ao fim de cada etapa. Se algo parecer errado, desligue a opção: posições e regras não dependem dela.

## 8. Limites

- **Nenhuma consulta nova rodou com a rede real.** Nada prova ainda que os sinais evitem perdas.
- Detectar um colapso não é evitá-lo. O aviso pode chegar junto com a queda.
- Com nós atrasados, "sem dados" pode ser frequente. Isso é proposital: falta não vira segurança.
- Não congele os cortes da exportação para aprendizado com poucas amostras. Ver D1 no [roadmap](ROADMAP.md#depois-da-527).
- A coleta para aprendizado ocupa cerca de 1,3 MB por dia (estimativa) e para no limite de 480 MB, com aviso.
