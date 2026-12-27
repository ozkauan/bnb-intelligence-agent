# Passagem do projeto

Atualizado em 27/12/2026. Serve para Claude, ChatGPT/Codex ou outro agente autorizado assumir sem depender de conversas antigas.

## Assumir em cinco passos

1. Leia [AGENTS.md](../../AGENTS.md) e [PROJECT_STATE](PROJECT_STATE.md). Juntos têm menos de 10 KB.
2. Confira se o estado ainda vale:

   ```bash
   git fetch origin
   git show origin/main:release-version.txt      # versão publicada ou em publicação
   git log --oneline -5 origin/main
   gh api 'repos/ozkauan/bnb-intelligence-agent/pulls?state=open' -q '.[]|[.number,.base.ref,.head.ref,.title]|@tsv'
   ```

3. Escolha a base certa. A 524 está na `main`, então trabalho novo parte dela. Branches antigas sobre `claude/integracao-522-524` precisam trazer a `main` antes de juntar.
4. Leia só o documento da tarefa, pela tabela de [AGENTS.md](../../AGENTS.md#o-que-ler).
5. Antes de mudar o código, leia as [armadilhas](ARCHITECTURE.md#armadilhas).

## O que não está no repositório

| Item | Onde fica |
|---|---|
| Diagnósticos em ZIP e relatórios com horários e valores das operações | Nos arquivos privados do projeto do Kauan. Peça quando precisar e nunca envie ao GitHub |
| Carteiras, configurações e histórico | No computador do Kauan, em `%LOCALAPPDATA%\BNBIntelligenceAgentV2` |
| Chave de assinatura | Secret do GitHub. Nenhum agente precisa dela |
| Conversas e pedidos | No projeto do Kauan. As conclusões ficam nesta memória |

Para comparar dois diagnósticos da mesma sessão sem reler tudo, use `Testes.exe --novidades <pacote 1 aberto> <pacote 2 aberto> <saída>`, do [PR 23](https://github.com/ozkauan/bnb-intelligence-agent/pull/23). Leia o resumo antes dos CSVs.

Se uma tarefa depender de um item que você não tem, marque o resultado como "dados insuficientes".

## Como o trabalho circula

1. O Kauan define o pedido e autoriza publicações.
2. Um agente implementa em branch própria e abre o PR com um `REVISAO-*.md`.
3. Outro agente revisa de forma independente. Até aqui, o Claude implementou e o ChatGPT revisou.
4. Cada ponto da revisão é reproduzido no commit revisado **antes** de corrigir, e ganha teste de regressão.
5. O Kauan decide. Só então há merge na `main`.

Quando duas frentes trabalham ao mesmo tempo, só uma altera a branch de integração. As outras abrem PR sobre ela.

## Publicar, depois da autorização

1. Confirme que `release-version.txt` e `BuildNumber`, em `src/19-JanelaEstado.cs`, têm o mesmo número, maior que o publicado.
2. Confirme a verificação do Windows no commit exato que vai entrar.
3. Peça ao Kauan para exportar o diagnóstico e copiar a pasta de dados.
4. Faça o merge e acompanhe o workflow `Publicar versao paper` até o fim.
5. Confira a versão no `update.json` da branch `updates`.
6. Registre a interrupção ou conclusão das 72 horas anteriores e atualize [PROJECT_STATE](PROJECT_STATE.md).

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
