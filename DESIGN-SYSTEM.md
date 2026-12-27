# Sistema visual

Base visual do BNB Intelligence a partir da build 520. Tudo sai de `src/50-UiTema.cs` (cores, fontes, medidas, formatos). Nenhuma tela cria cor ou fonte própria.

## Princípios

1. **Dado antes de decoração.** Sem emoji, neon, degradê ou ilustração. Cor sempre quer dizer alguma coisa.
2. **Desconhecido nunca vira zero.** Valor ausente aparece como `ND`, em cinza, e nenhum filtro o aprova.
3. **Cor nunca vem sozinha.** Todo estado tem ícone ou texto junto.
4. **Nada compra sem querer.** Atalhos navegam. Ordem manual exige a tese e o botão "Simular compra".
5. **Nada se mexe à toa.** Atualizar preço não muda a posição do card, a seleção nem a rolagem.

## Cores

| Nome | Valor | Uso | Contraste sobre `Panel` |
|---|---|---|---|
| `Bg` / `BgAlt` | `#0B0D10` / `#101217` | Fundo da janela, cabeçalhos | |
| `Panel` / `Card` | `#15181E` / `#191C23` | Painéis e blocos | |
| `Hover` / `Pressed` | `#20242D` / `#272C37` | Mouse e clique | |
| `Border` / `BorderStrong` | `#282D37` / `#363D49` | Divisões | |
| `Text` | `#F1F3F6` | Valores e títulos | 16,0 |
| `Text2` | `#A0A8B8` | Texto comum | 7,4 |
| `Text3` | `#858DA0` | Legendas e `ND` | 5,3 |
| `Gold` | `#F3BA2F` | Marca, tela ativa, `PAPER MODE` | 10,1 |
| `Blue` | `#5277FF` | Ação principal e seleção | |
| `BlueText` | `#8AA2FF` | Links | 7,4 |
| `Green` | `#22D3A1` | Ganho, regra atendida | 9,2 |
| `Red` | `#FF5268` | Perda, risco, reprovado | 5,6 |
| `Amber` | `#F5B942` | Atenção, dado pendente | |
| `Purple` | `#A78BFA` | Inteligência, indícios, narrativa | 6,5 |
| `Cyan` | `#38BDF8` | Observação e informação | 8,3 |

O mínimo recomendado para texto comum (WCAG AA) é 4,5.

## Texto

Segoe UI, que já vem no Windows e tem algarismos de mesma largura, então os números não dançam. Tamanhos em pixels lógicos: 10,5 a 11,5 para legendas, 12 a 13 para texto, 14,5 a 15 para ticker e market cap, 18 a 20 para indicadores. A Inter foi descartada porque seus algarismos comuns têm larguras diferentes e ela teria de ser distribuída junto.

Formatos (`Fmt`): `$1.34M`, `+25.6%`, `$0.0₄1982` para preços muito pequenos, `ND` para ausente.

## Medidas e DPI

- Espaçamentos em múltiplos de 4. Cantos de 4 a 8.
- Cabeçalho 52, barra de status 28, painel lateral de 360 a 480.
- Cards: Compacto 76, Normal 98, Expandido 134.
- Toda medida passa por `Theme.S()`, que converte para a escala do Windows (100% a 200%). A escala é lida uma vez, ao abrir o programa.

## Ícones

Traçados do [Lucide](https://lucide.dev) (licença ISC), guardados como texto em `51-UiIcones.cs` e desenhados na cor e no tamanho pedidos. Não há arquivo de imagem no pacote.

## Natureza do dado

| Aparência | Significado |
|---|---|
| Borda contínua | Valor informado por uma fonte |
| Borda tracejada | Indício ou estimativa, não é prova |
| Relógio e tom apagado | Dado antigo |
| `ND` | Sem dado. Não conta como seguro |

O texto que aparece ao parar o mouse traz significado, cálculo, fonte, horário e confiança.

## Componentes

| Arquivo | O que tem |
|---|---|
| `52-UiBase.cs` | Superfície com áreas clicáveis, dica, menu, rolagem, divisórias |
| `53-UiControles.cs` | Botão, chave, campo de texto e número, seletor, abas, tabela, aviso |
| `58` a `60` | Card, lista e tabela de tokens (só desenham o que está visível) |
| `61-UiPainelFiltros.cs` | Filtros visuais e presets |
| `62-UiGraficos.cs` | Candles, linhas, barras, mapa de transferências |
| `63-UiInspetor.cs` | Painel lateral do token |
| `64-UiCasca.cs` | Cabeçalho, barra de status, busca Ctrl+K |
| `65-UiAgente.cs` | Indicadores, uso de limites, funil, linha do tempo |

Um componente só desenha. Consultas à internet e regras ficam nos arquivos do motor.
