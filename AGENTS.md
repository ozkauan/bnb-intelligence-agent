# Guia para agentes de IA

Aplicativo Windows em C# 5 (WinForms) que analisa meme tokens da BNB Chain e simula operações. **Só paper trading:** não há carteira, chave privada nem assinatura de transação. O objetivo é descobrir se existe vantagem estatística depois dos custos.

Este arquivo é carregado em toda sessão, então é curto. **Leia primeiro o [estado atual](docs/memoria/PROJECT_STATE.md) e depois só o documento da sua tarefa.**

## O que ler

| Tarefa | Documento |
|---|---|
| Saber o que está publicado, em revisão ou em andamento | [PROJECT_STATE](docs/memoria/PROJECT_STATE.md) |
| Assumir o projeto ou passar adiante | [HANDOFF](docs/memoria/HANDOFF.md) |
| Escrever um estudo de cadeia, risco ou dados | [CONTRACTS](docs/memoria/CONTRACTS.md) |
| Trabalhar na rodada P1 (cotações, scanner, execução, redes, modelos) | [CONTRACTS-P1](docs/memoria/CONTRACTS-P1.md) |
| Trabalhar na rodada P1.1 (integridade financeira, saídas, scanner, custos, prontidão) | [CONTRACTS-P11](docs/memoria/CONTRACTS-P11.md) |
| Trabalhar na rodada P2 (Solana e Ethereum em Paper Mode, análise pós-operação) | [CONTRACTS-P2](docs/memoria/CONTRACTS-P2.md) |
| Mexer no código | [ARCHITECTURE](docs/memoria/ARCHITECTURE.md) |
| O que cada versão publicada trouxe | [BUILDS](docs/memoria/BUILDS.md) |
| Validação de 72 horas, coortes e compatibilidade | [VALIDATION](docs/memoria/VALIDATION.md) |
| Reverter versão ou recuperar dados | [RECOVERY](docs/memoria/RECOVERY.md) |
| Usar um diagnóstico real sem expor dados | [PRIVACY](docs/memoria/PRIVACY.md) |
| Regras de compra, saída, risco e valores padrão | [STRATEGIES](docs/memoria/STRATEGIES.md) |
| Entender por que algo é assim | [DECISIONS](docs/memoria/DECISIONS.md) |
| Investigar um defeito | [BUG_HISTORY](docs/memoria/BUG_HISTORY.md) |
| Fontes de dados, limites e falhas | [API_HEALTH](docs/memoria/API_HEALTH.md) |
| Hipóteses, laboratórios e amostras | [EXPERIMENTS](docs/memoria/EXPERIMENTS.md) |
| O que os dados mostraram sobre o mercado | [MARKET_RESEARCH](docs/memoria/MARKET_RESEARCH.md) |
| O que as operações simuladas ensinaram | [TRADE_ANALYSIS](docs/memoria/TRADE_ANALYSIS.md) |
| Nuvem, motor separado, banco e outras redes (só plano) | [CLOUD](docs/memoria/CLOUD.md) |
| Próximas etapas e propostas | [ROADMAP](ROADMAP.md) |
| Telas | [DESIGN-SYSTEM](DESIGN-SYSTEM.md) e [UI-REDESIGN](UI-REDESIGN.md) |
| Uso, compilação e publicação | [README](README.md) |

Os `REVISAO-*.md` são o registro completo de cada entrega. Abra um deles só quando a memória apontar para ele.

## Regras que não mudam sem o Kauan pedir

1. Somente paper trading. Nada de dinheiro real, carteira ou assinatura.
2. **Merge na `main` pode publicar para os usuários.** Só com autorização explícita do Kauan para aquela versão.
3. Parâmetros, stops, alvos, limites, perfis e bloqueios não mudam sem autorização.
4. Mudou regra de compra ou saída, muda a coorte do motor, e as amostras não se misturam.
5. Dado ausente é desconhecido. Nunca vira zero, aprovação ou sinal de segurança.
6. Nenhum preço inventado, nenhum preço futuro em decisão, nenhum dado do Shadow como execução.
7. Separe o que é comprovado do que é hipótese. Poucas operações não provam rentabilidade.
8. Serviço pago, conta ou credencial só com autorização. Nenhum modelo de IA altera regras de risco ou autoriza operações.
9. Teste não é enfraquecido, pulado ou apagado para passar.
10. **O repositório é público.** Não entram diagnósticos, credenciais, e-mails, caminhos do computador, configurações pessoais nem histórico de operações. Ver [PRIVACY](docs/memoria/PRIVACY.md).

## Compilar e testar

- O compilador é o `csc.exe` do .NET Framework, com **C# 5**. O comando está no [README](README.md#compilar).
- Todo pull request compila e roda a suíte completa no Windows (`.github/workflows/verificar.yml`). Ele nunca publica.
- Rode só o que mudou: `Testes.exe --so "522,interface"`. As opções estão em [ARCHITECTURE](docs/memoria/ARCHITECTURE.md#testes).
- Mudança que não deveria afetar decisões precisa de `--decisoes` idêntico antes e depois.

## Entrega

Uma branch e um PR por assunto. Para cada defeito ou hipótese: confirmado, refutado ou inconclusivo, evidência, causa, impacto, correção, teste e limites. Textos em português do Brasil.

## Atualizar a memória

Faça isto no mesmo PR da mudança:

1. **Um fato, um lugar.** Procure antes de escrever, e corrija a linha antiga em vez de acrescentar outra.
2. Edite só o documento do assunto. Defeito vai em BUG_HISTORY, decisão em DECISIONS, hipótese em EXPERIMENTS, regra em STRATEGIES.
3. Escreva a conclusão, a data e a evidência (PR, commit ou teste). O detalhe fica no `REVISAO-*.md`.
4. PROJECT_STATE muda quando algo é publicado, instalado, integrado ou decidido, e usa as palavras definidas nele. "Instalado" só com confirmação do Kauan. Publicação também entra em BUILDS. Em PRs experimentais paralelos, quem integra faz essa atualização, para evitar conflitos.
5. Troque a data no topo do documento e confira os links.
6. Confira a regra 10 antes do commit.

Cada documento deve caber em cerca de 10 KB. Se passar disso, resuma o que já foi encerrado.
