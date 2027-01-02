# Build 530: Multichain e novo cartão de PnL

02/01/2027. [PR 66](https://github.com/ozkauan/bnb-intelligence-agent/pull/66). **Só Paper Mode.** O Kauan aprovou o visual e autorizou, só para esta versão, o commit do número, um único merge e a publicação. Base: `main` em `fac4c51`, com a build 529 publicada.

Publicar, instalar e validar são três coisas diferentes. Este documento trata da publicação. A instalação só conta quando o Kauan confirmar.

## 1. O que entra

| Parte | Commit revisado | Relatório |
|---|---|---|
| Rodada P2: BNB, Solana e Ethereum em Paper Mode | `31cecf4` | [REVISAO-RODADA-P2](REVISAO-RODADA-P2.md) |
| Novo cartão de PnL e editor | `2d34de0`, que contém o anterior | [REVISAO-530-CARTAO](REVISAO-530-CARTAO.md) |

**Diferença para `2d34de0`.** No programa, só o número da build, em `src/19-JanelaEstado.cs`. Fora dele, `release-version.txt`, o teste `tests/atualizador/Grupo-publicada.ps1` e documentos. Para conferir:

```bash
git diff 2d34de0 -- src tests atualizador downloads juntar.ps1 .github release-version.txt
```

O teste mudou porque partia só da 528. Agora parte também da 529, que é a versão publicada e instalada.

## 2. O que vem ligado e desligado

| Vem ligado | Vem desligado |
|---|---|
| Cartão ZIKAO, para quem nunca salvou um estilo. Quem já tem um estilo continua com ele até usar "Aplicar novo visual" | Solana e Ethereum. Cada rede liga sozinha, e "Ligar as três redes" liga tudo |
| Análise pós-operação, sem consulta nova | Preço depois da venda, hipóteses em Shadow e os demais estudos de rede |
| Escolha da rede no alto das telas | `filas_saida`, `scanner_corrigido` e `relogio_protegido`. Ligar qualquer uma abre outra coorte |
| | Moeda do cartão diferente de US$. Escolher outra consulta a Binance ou o Banco Central, sem custo |

O motor da BNB continua V7.4, com a mesma coorte, filtros, limites, stops, alvos e entrada de US$ 5. **Esta versão não é autorização para operar com dinheiro real.**

## 3. Evidências

| Prova | Resultado |
|---|---|
| Decisões contra a 529, com o número 530 | 84.076 linhas idênticas |
| Suíte completa no Windows, em `2d34de0` | 389.346 verificações, 0 falhas. [Execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/53321191660) |
| Atualizador no Windows, 11 grupos, em `2d34de0` | 3.085 verificações, 0 falhas. [Execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/53321191692) |
| Suíte completa no Windows, no commit do número 530, `1a912d4` | 389.344 verificações, 0 falhas. [Execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/53325055488) |
| Atualizador no Windows, no mesmo commit | 3.140 verificações, 0 falhas, com a passagem da 528 e da 529 para a 530 e a volta. [Execução](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/53325055559) |
| Seis horas com dados reais, três redes | Feitas em `ce732e9`, antes do cartão. Não repetidas: o que veio depois não muda motor, scanner nem ciclo |
| Contrato de compatibilidade | Decisão `09f173ac4c653056`, contagem `18823eeb06489e39`, estudo `0aedd826372b6ee2`. Iguais aos de `2d34de0` |
| Revisão independente | Feita pelo Claude, no lugar do ChatGPT. `2d34de0` e `1a912d4` aprovados |

## 4. Como atualizar

A 529 instalada já tem o atualizador novo, então a 530 chega na próxima abertura.

1. Anote saldo, posições abertas e horas da validação. Exporte o diagnóstico em **Diagnósticos**.
2. Feche pelo X e espere fechar. **Você tem 30 minutos entre fechar e reabrir** para manter a contagem seguida.
3. **Backup:** `Win+R`, abra `%LOCALAPPDATA%` e copie a pasta `BNBIntelligenceAgentV2` inteira para outro lugar.
4. Abra como sempre. A janela deve mostrar **BUILD 530**. O Auto Paper sempre abre desligado: ligue se usava.

## 5. O que conferir depois de abrir

- Saldo, posições e número de operações da BNB iguais aos anotados.
- **Saídas ligadas**, se houver posição aberta.
- **Diagnósticos › Estabilidade:** mesma coorte e horas acumuladas.
- Solana e Ethereum desligadas.
- Um cartão de PnL aberto em **Portfólio**, com o botão "Aplicar novo visual" se já havia um estilo salvo.

Depois de um dia assim, ligue a Solana. Um dia depois, a Ethereum. Os passos estão em [Ativação gradual](REVISAO-RODADA-P2.md#14-ativação-gradual).

## 6. Como voltar

Feche a 530 e execute `Restaurar-versao.cmd`, na pasta do aplicativo. Ele volta à 529 e não reinstala a 530. A carteira da BNB é a mesma, com o que foi feito na 530. A contagem seguida recomeça, e a acumulada fica guardada.

A 529 ignora a pasta `redes-paper`: as posições de Solana e Ethereum ficam paradas, sem venda, até a 530 voltar.

## 7. Limites

- **Não testado:** o computador do Kauan, dias seguidos com as três redes, um ciclo completo da Ethereum pelas regras de verdade e um cartão com uma operação real.
- Nenhum resultado mostra vantagem depois dos custos, em nenhuma rede.
- Os outros limites estão nos dois relatórios da seção 1.

## 8. Publicação

02/01/2027. Um único merge, `1a28350`, com os mesmos arquivos do commit testado, `1a912d4`. [Execução do workflow](https://github.com/ozkauan/bnb-intelligence-agent/actions/runs/53327606013).

| Conferido no canal | Resultado |
|---|---|
| Versão em `v2/manifesto.json` | 530, só paper trading |
| Assinatura | Válida, com a mesma chave das builds anteriores |
| Código | 3.676.690 bytes, SHA-256 `e408e1f38cc697b7f03f5488c7f31aa73e092209d10c216fc5411081f958cce9` |
| Pacote compactado | 1.209.154 bytes, SHA-256 `d32f6ba70f479df251789fe17fcd02fe7a447cac91c452fcd2cfc3b748c052f3`. Abre sem erro |
| Correspondência com a `main` | Os 237 arquivos de `src/` são iguais |
| Canal antigo, `update.json` | Não mudou um byte. Continua na 528, com o atualizador novo |
