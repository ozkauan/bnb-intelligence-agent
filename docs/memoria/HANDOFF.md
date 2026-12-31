# Passagem do projeto

Atualizado em 31/12/2026. Serve para Claude, ChatGPT/Codex ou outro agente autorizado assumir sem depender de conversas antigas.

## O projeto em um minuto

- **O quê:** aplicativo Windows em C# 5 que procura meme tokens na BNB Chain e simula compras e vendas. Nunca opera dinheiro real.
- **Para quê:** descobrir se existe vantagem depois dos custos. Até agora não está provado.
- **Como decide:** scanner de 30 s, observação, confirmação com cotação nova, compra simulada e monitor de saídas de 5 s.
- **Como sai uma versão:** merge na `main` assina e publica. Quem usa recebe na próxima abertura. Por isso, só com autorização do Kauan.
- **Dono:** Kauan define, autoriza e usa. Claude e ChatGPT implementam e revisam.
- **Onde costuma dar errado:** dado ausente virando valor, hora errada, cópia contada como prova nova e caso sem dados fora da conta.

## Assumir em cinco passos

1. Leia [AGENTS.md](../../AGENTS.md) e [PROJECT_STATE](PROJECT_STATE.md). Bastam para começar.
2. Confira se o estado ainda vale:

   ```bash
   git fetch origin
   git show origin/main:release-version.txt      # versão publicada ou em publicação
   git log --oneline -5 origin/main
   gh api 'repos/ozkauan/bnb-intelligence-agent/pulls?state=open' -q '.[]|[.number,.base.ref,.head.ref,.title]|@tsv'
   ```

3. Escolha a base certa. Trabalho novo parte da `main`. Enquanto as rodadas de infraestrutura, P1 e P1.1 não forem publicadas, elas são uma pilha: `main`, PR 57 (contém o 37), PR 46 e PR 47, nessa ordem. Branches antigas sobre `claude/integracao-522-524` precisam trazer a `main` antes de juntar.
4. Leia só o documento da tarefa, pela tabela de [AGENTS.md](../../AGENTS.md#o-que-ler).
5. Antes de mudar o código, leia as [armadilhas](ARCHITECTURE.md#armadilhas).

## O que não está no repositório

| Item | Onde fica |
|---|---|
| Diagnósticos em ZIP e relatórios com horários e valores das operações | Nos arquivos privados do projeto do Kauan. Peça quando precisar e siga a [política de privacidade](PRIVACY.md) |
| Carteiras, configurações e histórico | No computador do Kauan, em `%LOCALAPPDATA%\BNBIntelligenceAgentV2` |
| Chave de assinatura | Secret do GitHub. Nenhum agente precisa dela |
| Conversas e pedidos | No projeto do Kauan. As conclusões ficam nesta memória |

Para comparar dois diagnósticos da mesma sessão sem reler tudo, use `Testes.exe --novidades <pacote 1 aberto> <pacote 2 aberto> <saída>`, do [PR 23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23). Leia o resumo antes dos CSVs.

Se uma tarefa depender de um item que você não tem, marque o resultado como "dados insuficientes".

## Como o trabalho circula

1. O Kauan define o pedido e autoriza publicações.
2. Um agente implementa em branch própria e abre o PR com um `REVISAO-*.md`.
3. Outro agente revisa de forma independente. Em geral o Claude implementa e o ChatGPT revisa. A 525 foi revisada por outra sessão do Claude, a pedido do Kauan, e a P1.1 também, porque o ChatGPT não estava disponível.
4. Cada ponto da revisão é reproduzido no commit revisado **antes** de corrigir, e ganha teste de regressão.
5. O Kauan decide. Só então há merge na `main`.

Quando duas frentes trabalham ao mesmo tempo, só uma altera a branch de integração. As outras abrem PR sobre ela.

## Publicar, depois da autorização

1. Confirme que `release-version.txt` e `BuildNumber`, em `src/19-JanelaEstado.cs`, têm o mesmo número, maior que o publicado.
2. Confirme a verificação do Windows no commit exato que vai entrar.
3. Peça ao Kauan para exportar o diagnóstico e copiar a pasta de dados.
4. Faça o merge e acompanhe o workflow `Publicar versao paper` até o fim.
5. Confira a versão em `update.json` e em `v2/manifesto.json`, na branch `updates`. Os dois têm o mesmo número enquanto o código couber em 2 MiB. Acima disso, `update.json` fica na versão de transição.
6. Registre a interrupção ou conclusão das 72 horas anteriores e atualize [PROJECT_STATE](PROJECT_STATE.md) e [BUILDS](BUILDS.md).

Para desfazer, siga [RECOVERY](RECOVERY.md#no-canal-de-publicação).

## Entregar o trabalho

Antes de parar, deixe no PR:

- o que foi pedido e o que ficou pronto;
- commit testado e resultado da suíte;
- o que não foi verificado, com o motivo;
- decisões que esperam o Kauan;
- próximo passo concreto.

Depois atualize a memória pelo [procedimento](../../AGENTS.md#atualizar-a-memória). Trabalho sem push se perde.

## Texto para abrir uma sessão nova

> Leia `AGENTS.md` e `docs/memoria/PROJECT_STATE.md` do repositório ozkauan/bnb-intelligence-agent. Confira no GitHub se o estado ainda vale. Minha tarefa é: … . Leia só os documentos indicados para ela. Não publique, não faça merge e não altere parâmetros.

## Obsidian

Abra a pasta do repositório como cofre. Os links são relativos e funcionam no GitHub e no Obsidian. Nenhum plugin é necessário. A pasta `.obsidian/` é local e está no `.gitignore`.
