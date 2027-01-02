# Sistema visual

Identidade ZIKAO, a partir do protótipo ZIKAO 69. Atualizado em 02/01/2027. Tudo sai de `src/50-UiTema.cs` (cores, fontes, medidas, formatos) e `src/51-UiMarca.cs` (marca). Nenhuma tela cria cor ou fonte própria.

## Princípios

1. **Dado antes de decoração.** Sem emoji, neon, degradê ou ilustração. Cor sempre quer dizer alguma coisa.
2. **Desconhecido nunca vira zero.** Valor ausente aparece como `ND`, em cinza, e nenhum filtro o aprova.
3. **Cor nunca vem sozinha.** Todo estado tem sinal, ícone ou texto junto.
4. **Nada compra sem querer.** Atalhos navegam. Ordem manual exige a tese e o botão "Simular compra".
5. **Nada se mexe à toa.** Atualizar preço não muda a posição do cartão, a seleção nem a rolagem.
6. **Linhas, e não caixas.** Os painéis são separados por divisórias finas. Bloco preenchido é só para controle, seleção e aviso.

## Marca

- Logo: Vigília 06, nos arquivos entregues, sem nenhuma alteração. `51-UiMarca.cs` guarda o PNG horizontal para fundo escuro e o ICO. O teste confere o SHA-256 dos dois e a proporção em todos os tamanhos.
- Nunca redesenhar, recolorir, cortar, girar ou esticar. A largura sempre sai da proporção do arquivo.
- Onde aparece: cabeçalho, título e ícone da janela, janelas secundárias e cartão de PnL. No modelo ZIKAO, sempre no alto à direita. No clássico, só com bloco escuro.
- O nome técnico do programa, as pastas, as chaves e o executável continuam os mesmos.

## Cores

| Nome | Valor | Uso |
|---|---|---|
| `Bg` / `BgAlt` | `#0B0706` / `#15110F` | Fundo da janela e das telas |
| `Card` / `Over` | `#1C1816` / `#1F1B19` | Controles, menus e janelas |
| `Hover` / `Pressed` / `Selected` | `#231F1D` / `#38322F` / `#2C1A0D` | Mouse, clique e seleção |
| `Border` / `BorderStrong` | `#23201D` / `#312D2B` | Divisórias |
| `Text` / `Text2` / `Text3` | `#EEECEB` / `#B5B0AD` / `#979290` | Valores, texto comum, legendas e `ND` |
| `Gold` | `#FE6B04` | Laranja da ação principal. O nome é anterior à marca |
| `Focus` | `#FE843D` | Laranja legível como texto: aba ativa, link, foco do teclado |
| `Ivory` | `#E3D5CB` | Preço atual no gráfico, linha do patrimônio, Oportunidade |
| `Green` | `#5BEDC9` | Ganho, compra, regra atendida |
| `Red` / `Danger` | `#EB4E75` / `#D22B42` | Perda e perigo. `Danger` é a faixa de posições sem monitoramento e a parada |
| `Amber` | `#FAEB66` | Espera, dado ausente ou atrasado |
| `Purple` | `#AD85DA` | Risco do token acima do limite |
| `Blue` | `#7F9FDB` | Observação e informação |
| `Paper` | `#C6BDA9` | Só o selo `PAPER MODE`, na tela e no cartão |

Um valor dentro do limite fica neutro. Rejeitado e "deixou de ser elegível" são cinza com ✕, porque recusar é o trabalho normal do agente, e não um problema.

## Texto

Segoe UI, que já vem no Windows e tem algarismos de mesma largura. O protótipo usa a Geist. Ela só vai junto no cartão de PnL, em `93-CartaoFonte.cs`, com os caracteres latinos e a licença OFL. Tamanhos em pixels lógicos: 11 a 12 para legendas, 12,5 a 13 para texto, 17 para o nome da tela, 20 ou mais para o número principal.

Formatos (`Fmt`): `$1.34M`, `+25.6%`, `$0.0₄1982` para preços muito pequenos, `ND` para ausente. Valor que não cabe nunca é cortado no meio: encolhe, perde casa decimal ou vai para o texto de ajuda.

## Medidas e DPI

- Cabeçalho 56, barra da tela 48, abas 40, rodapé 30, margem lateral 20, cantos de 6 a 10.
- Cartões: Compacto 70, Normal 116, Expandido 152.
- Toda medida passa por `Theme.S()`, que converte para a escala do Windows (100% a 200%). A escala é lida uma vez, ao abrir o programa.
- Tela que não cabe rola: `ScrollPage` na vertical e `WidePage` na horizontal, para tabelas largas. A barra da tela ganha outra linha em vez de cortar um botão.

## Ícones

Traçados do [Lucide](https://lucide.dev) (licença ISC), guardados como texto em `51-UiIcones.cs` e desenhados na cor e no tamanho pedidos.

## Natureza do dado

| Aparência | Significado |
|---|---|
| Valor simples | Informado por uma fonte |
| `~` antes do valor | Indício ou estimativa, não é prova. Vale para Insiders e Mesmo bloco |
| Relógio e tom apagado | Dado antigo |
| `ND` | Sem dado. Não conta como seguro |

O texto que aparece ao parar o mouse traz significado, cálculo, fonte, horário e confiança.

## Componentes

| Arquivo | O que tem |
|---|---|
| `51-UiMarca.cs` | Logo e ícone originais |
| `52-UiBase.cs` | Superfície com áreas clicáveis, dica, menu, rolagem, divisórias |
| `53-UiControles.cs` | Botão, chave, campo de texto e número, seletor, abas, tabela, aviso |
| `93-CartaoZikao.cs`, `93-CartaoMoeda.cs` | Desenho do cartão de PnL nos três formatos e a moeda de apresentação. As medidas partem do quadrado de 1080 das referências |
| `94-EditorCartao.cs`, `94-CartaoResultados.cs` | Editor do cartão e os totais por período, carteira e rede |
| `58` a `60` | Cartão, lista e tabela de tokens (só desenham o que está visível) |
| `61-UiPainelFiltros.cs` | Filtros visuais, presets e janelas flutuantes |
| `62-UiGraficos.cs` | Candles, linhas, barras, divisão do replay, mapa de transferências |
| `63-UiInspetor.cs` | Painel lateral do token. Ao lado das listas a partir de 1.500 px, por cima delas abaixo disso |
| `64-UiCasca.cs` | Cabeçalho, barra da tela, faixas de aviso (vermelha para dinheiro sem monitoramento, amarela para dado atrasado) em um `Stack`, que mantém a ordem mesmo quando o Windows troca a dos controles, busca Ctrl+K e rodapé, em que a fonte com falha nunca é cortada |
| `64-JanelaInferior.cs` | Painel recolhível no pé da janela (Decisões e Posições) e a regra da faixa de preços atrasados |
| `65-UiAgente.cs` | Faixa de números, funil, linha do tempo, páginas com rolagem |
| `66-UiNarrativas.cs` | Lista e detalhe dos temas |
| `67-UiConfiguracoes.cs` | Grupos e linhas de configuração |

Um componente só desenha. Consultas à internet e regras ficam nos arquivos do motor.
