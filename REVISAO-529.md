# Build 529: rodadas P1 e P1.1 e interface ZIKAO

31/12/2026. [PR 60](https://github.com/ozkauan/bnb-intelligence-agent/pull/60). **Só Paper Mode.** O Kauan aprovou a interface e autorizou, só para esta versão, a integração, um único merge e a publicação. Base: `main` na build 528 (`6e894f9`).

Publicar, instalar e validar são três coisas diferentes. Este documento trata da publicação. O Kauan confirmou em 01/01/2027 que a 529 está instalada e funcionando. Falta confirmar se saldo, posições e horas foram preservados, e a validação operacional não está concluída.

## 1. O que entra

| Parte | Commit revisado | Relatório |
|---|---|---|
| Rodada P1, PR 46 | `5c98c35` | [REVISAO-RODADA-P1](REVISAO-RODADA-P1.md) |
| Rodada P1.1, PR 47 | `4560645` | [REVISAO-RODADA-P11](REVISAO-RODADA-P11.md) |
| Interface ZIKAO, PR 59 | `c0e8347` | [REVISAO-ZIKAO](REVISAO-ZIKAO.md) |
| Documentos da 528, PR 58 | `5949fda` | [REVISAO-INFRAESTRUTURA](REVISAO-INFRAESTRUTURA.md#20-publicação-da-build-528) |

Os quatro formam uma linha só: `c0e8347` já contém os outros. Nada foi juntado de novo.

**Diferença para `c0e8347`.** No programa, só o número da build, em `src/19-JanelaEstado.cs`. Fora dele, `release-version.txt`, o teste `tests/atualizador/Grupo-publicada.ps1`, a linha dele no workflow de verificação e documentos. Para conferir:

```bash
git diff c0e8347 -- src tests atualizador downloads juntar.ps1 .github release-version.txt
```

## 2. O que vem ligado e desligado

| Vem ligado | Vem desligado |
|---|---|
| Interface ZIKAO | As 13 opções da P1: cotações, scanner em Shadow, diagnóstico de operações, execução simulada, três redes, forense e modelos |
| Diário financeiro das carteiras e bloqueio de novas entradas sem prova de integridade | `filas_saida` e `scanner_corrigido`. Ligar qualquer uma abre outra coorte |
| Medida da idade das cotações, sem consulta nova | Todas as consultas novas à BNB Chain, da P0 e da P1, e `StrictBlocks` |
| Aba Prontidão, sem nenhuma janela registrada | J7 |
| Coleta passiva para aprendizado, igual à 528, sem consulta à rede | |

Motor V7.4, coorte, filtros, limites, stops, alvos e entrada de US$ 5 não mudaram. **Esta versão não é autorização para operar com dinheiro real.**

## 3. Evidências

| Prova | Resultado |
|---|---|
| Decisões contra a 528, mesmas entradas | 84.076 linhas idênticas |
| Compilação, autoteste e suíte completa no Windows, commit `50ea0c3` | 364.639 verificações, 0 falhas. [Execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52988902316) |
| Atualizador no Windows, 11 grupos | 3.085 verificações, 0 falhas. [Execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52988902309) |
| Contrato de compatibilidade | Decisão `e124a26040754603`, contagem `18823eeb06489e39`, estudo `98df9f987cdace5b`. Iguais aos de `c0e8347` |
| Tamanho | 2.870.533 bytes de código, 937.671 compactados. O limite do atualizador 2 é 16 MiB |

**Da 528 para a 529**, no Windows, com o código publicado da 528, o atualizador de verdade, chave de teste e dados fictícios: caixa de US$ 297,27, uma posição aberta, duas operações, um parâmetro alterado, limite de 5 GB e 40 horas de observação.

| Passo | Resultado |
|---|---|
| Atualizar | Assinatura, hash, compilação e autoteste aprovados. `update.json` não muda |
| Abrir a 529 | Caixa, posição, operações, preferências, 5 GB e coorte iguais. Histórico permanente e base de aprendizado continuam byte a byte. As 40 horas seguidas continuam |
| Vender na 529, abrir na 528 e de novo na 529 | A venda aparece uma vez só, nas duas |
| `Restaurar-versao.cmd` | Volta à 528 com os dados iguais e não reinstala a 529. A observação acumulada fica guardada |
| 528 com o atualizador antigo | Continua na 528, sem erro |

A pasta de dados continua `BNBIntelligenceAgentV2`. Nada foi renomeado nem migrado por causa da marca.

## 4. O teste instável `p1.1 scanner mesmas regras`

**Causa provada. É o relógio da simulação, e não uma diferença nas regras.** O teste compara o scanner atual com o corrigido em três horas simuladas e exige que cada token a mais do corrigido tenha o motivo escrito.

- O scanner atual espera "mais de 90 s" entre páginas, e três ciclos dão de 88,8 a 90,9 s. Uma página que demora um pouco mais muda de que lado do limite ele cai.
- O corrigido escreve o motivo com um modelo do atual que não conta a demora da página. Quando os dois discordam, um token a mais fica sem motivo.

| Situação, no Linux | Tokens sem motivo |
|---|---|
| Máquina livre | 0 |
| 24 repetições com a máquina carregada | 2, nas 24 |
| Máquina livre, página atrasada de propósito em 50, 150 e 600 ms | 2, 10 e 18 |
| Página atrasada em 300 ms, descontando a demora do relógio do scanner atual | 0 |

**Impacto:** só a coluna de motivo de `motor_experimental.csv`, gravada com `scanner_corrigido` ligado, que vem desligado. Em todas as repetições, o mesmo token no mesmo instante teve o mesmo julgamento nos três perfis: 0 diferentes em mais de 3.800. Com fontes reais, cerca de 1% dos tokens a mais pode ficar sem motivo no registro. O teste e o critério não foram alterados. A correção do modelo fica para antes de ligar a opção.

## 5. Como atualizar

**A 529 só chega a quem já trocou o atualizador.** Com o antigo, o programa para na 528.

1. Anote saldo, posições abertas e horas da validação. Exporte o diagnóstico em **Diagnósticos**.
2. Feche pelo X e espere fechar. Não mude parâmetros. **Você tem 30 minutos entre fechar e reabrir** para manter a contagem seguida.
3. **Backup:** `Win+R`, abra `%LOCALAPPDATA%` e copie a pasta `BNBIntelligenceAgentV2` inteira para outro lugar. Copie também a pasta do aplicativo, onde ficam `Agent.cs` e `iniciar.cmd`.
4. Abra como sempre. Se aparecer **BUILD 528**, confira o saldo e troque o atualizador em **Configurações › Interface**, quadro **Dados e atualizações**, botão **Atualizador**, e confirme em **Trocar**. Feche pelo X e abra de novo.
5. Se aparecer **BUILD 529**, confira a lista da seção 6. O Auto Paper sempre abre desligado: ligue se usava.

## 6. O que conferir depois de abrir

- **BUILD 529** no título da janela.
- Saldo, posições e número de operações iguais aos anotados.
- **Saídas ligadas**, se houver posição aberta. Sem elas, uma faixa vermelha aparece.
- **Diagnósticos › Estabilidade:** mesma coorte e horas acumuladas.
- **Portfólio › Histórico › Integridade:** nenhuma carteira bloqueada.
- **Configurações:** limite de armazenamento igual ao seu, e estudos desligados.

## 7. Como voltar

1. Feche a 529 e copie a pasta de dados outra vez.
2. Execute `Restaurar-versao.cmd`, na pasta do aplicativo. Ele volta à versão que estava antes e não reinstala a 529.
3. Confira a build, o saldo e as posições.

As operações feitas na 529 são mantidas. A contagem seguida recomeça, porque a versão antiga não conhece a prova do código novo. A acumulada fica guardada. Só restaure a cópia da pasta de dados se uma carteira estiver errada, porque isso apaga o que foi feito depois dela. Outros casos em [RECOVERY](docs/memoria/RECOVERY.md).

## 8. Limites e riscos conhecidos

- **Relógio do Windows que volta atrasa as saídas.** Já existe na 528. Com a hora 10 minutos para trás, uma venda simulada levou 485 s, contra 5 s. Corrigir muda o motor e espera autorização.
- **Um 429 do scanner ainda cala as saídas** enquanto `filas_saida` estiver desligada.
- **A página de pools novos ainda vem a cada 180 a 240 s** enquanto `scanner_corrigido` estiver desligado.
- **O bloqueio de integridade pode agir sem necessidade.** Uma diferença sem explicação para as entradas daquela carteira, e não as saídas, até a pessoa decidir.
- O ícone fixado na barra de tarefas e o atalho continuam os antigos.
- **Não testado:** o computador do Kauan, antivírus real, fontes reais, um dia de uso, queda física de energia e monitores com escalas diferentes.
- Nenhum resultado mostra vantagem depois dos custos.

## 9. Publicação

31/12/2026. Um único merge, `1551b71`, com a mesma árvore de arquivos do commit testado, `50ea0c3`. [Execução do workflow](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/52992285490).

| Conferido no canal | Resultado |
|---|---|
| Versão em `v2/manifesto.json` | 529, só paper trading |
| Assinatura | Válida, com a mesma chave das builds 526, 527 e 528 |
| Código | 2.870.533 bytes, SHA-256 `7a4e311608733cf64d2df5133fac015bd52e0fc5a637ad3f14420e6f1abcc567` |
| Pacote compactado | 937.671 bytes, SHA-256 `353d460e1c3e7bfc03ecb4b7abc4bc105b68b965b2dc5ec71578aa3f14bd15bd`. Abre sem erro |
| Correspondência com a `main` | Os 192 arquivos de `src/` são iguais |
| Canal antigo, `update.json` | Não mudou um byte. Continua na 528, com o atualizador novo |

Os PRs 38 a 47, 58 e 59 foram encerrados sem merge. Os PRs 16, 17, 19, 21 e 22 não fazem parte desta versão.
