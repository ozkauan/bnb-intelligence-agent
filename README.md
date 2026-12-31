# BNB Intelligence Agent

Aplicativo Windows que procura meme tokens na BNB Smart Chain, reúne sinais de mercado e de segurança sobre eles e testa estratégias em uma carteira virtual.

> **Toda negociação é simulada (paper trading).** O programa não conecta carteira, não pede chave privada ou seed phrase e não assina nem envia transações. Compras, vendas, saldo e resultado existem apenas em arquivos no seu computador. Resultado simulado não é evidência de lucro real, e nada aqui é recomendação de investimento.

![Pulse com dados de demonstração](docs/interface/01-pulse.png)

_Tela do Pulse. Todos os tokens e valores da imagem são fictícios._

## O que o aplicativo faz

- **Pulse e Descobrir:** consulta fontes públicas a cada 30 segundos e lista tokens com preço, liquidez, volume, oportunidade e risco.
- **Decisão explicada:** o painel lateral mostra cada regra do agente como atendida, reprovada ou sem dado.
- **Auditoria:** verifica honeypot, impostos, permissões do contrato e concentração de holders. Quando falta um dado, mostra `ND` em vez de supor que está tudo certo.
- **Paper trading:** simula entradas e saídas descontando gas, taxa, desvio de preço, impostos do token e impacto na liquidez. O modo automático começa sempre desligado.
- **Limites de risco:** perda diária, sequência de perdas, exposição e drawdown bloqueiam novas entradas virtuais.
- **Laboratório e replay:** acompanha tokens observados e reaplica regras simplificadas sobre cotações gravadas.
- **Funil e origem dos dados:** mostra em que regra cada token parou, de onde veio cada dado e quando duas fontes discordam.
- **Narrativas sociais (observação):** agrupa publicações por assunto, estima o estágio, separa possíveis originais e cópias e acompanha o preço depois. Não influencia as compras.
- **Custos:** separa gas, taxas, impostos, desvio e impacto antes, durante e depois de cada operação.
- **Viabilidade:** calcula quanto o token precisa subir para empatar e para ganhar 5%, 10%, 20% e 30% depois dos custos.
- **Fichas:** cada operação encerrada ganha um registro com motivos, custos, melhor e pior momento e o que aconteceu depois da venda, separando fatos de hipóteses.
- **Diagnóstico:** mostra a saúde das fontes, registra a estabilidade hora a hora e exporta um ZIP conferido, sem credenciais.

Os setups são Migrated Four.meme, New Pool, Momentum e Narrativa. Os perfis são Conservador, Moderado e Agressivo, com a opção de uma carteira única. Valores e limites iniciais podem ser alterados na tela e são hipóteses de teste.

### Fontes de dados

DEX Screener, GeckoTerminal, GoPlus, Honeypot.is, um nó RPC público da BNB Smart Chain (somente leitura) e o RSS do Cointelegraph. Nenhuma delas exige chave.

Três integrações são opcionais:

- **X:** só funciona com a variável de ambiente `BNB_X_BEARER`, usando a sua própria API. O X pode cobrar pelas consultas.
- **J7 Tracker:** publicações sociais em tempo real, com uma conta sua. Fica desligada até você colar um código de acesso, que vale 12 horas e não é gravado. Testada só com servidor simulado. Detalhes em [REVISAO-523.md](REVISAO-523.md).
- **Axiom Pulse:** leitura experimental dos endereços visíveis em uma aba aberta no Brave.

### Onde ficam os dados

Em `%LOCALAPPDATA%\BNBIntelligenceAgentV2`: carteiras virtuais, observações, preferências, capturas do replay e logs. Atualizar o programa não apaga essa pasta. Faça uma cópia dela antes de testar mudanças no código, porque uma versão compilada por você usa a mesma pasta.

## Compilar

Você precisa de Windows x64 com .NET Framework 4.5 ou mais recente. Não é preciso instalar Visual Studio nem pacotes: o compilador `csc.exe` já vem com o .NET Framework. Ele só aceita **C# 5**, então recursos mais novos da linguagem não compilam.

No PowerShell, na raiz do repositório:

```powershell
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fx\csc.exe" /nologo /codepage:65001 /langversion:5 /target:winexe /platform:x64 /optimize+ `
  /out:BNB-Intelligence-App.exe `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll `
  "/r:$fx\WPF\UIAutomationClient.dll" "/r:$fx\WPF\UIAutomationTypes.dll" "/r:$fx\WPF\WindowsBase.dll" `
  src\*.cs
```

São as mesmas opções usadas na publicação. O `.exe` é ignorado pelo Git.

### Organização do código

O código fica em `src/`, dividido por responsabilidade. Os arquivos `Janela*` são partes da mesma classe `MainForm`, os `Ui*` são componentes visuais que não conhecem as regras do agente, e os `Api*` são partes de `PublicApi`.

O número no início do nome define a ordem em que a publicação junta os arquivos. Ao criar um arquivo, use o mesmo formato, com `using` no topo. Para gerar a versão junta localmente:

```powershell
powershell -ExecutionPolicy Bypass -File .\juntar.ps1
```

O `Agent.cs` gerado é ignorado pelo Git. **Não edite esse arquivo**, porque ele é recriado a cada publicação.

## Executar

```powershell
.\BNB-Intelligence-App.exe
```

Só uma janela pode ficar aberta por vez. Para começar a simular, confira o valor de entrada na tela Agente e inicie o Auto Paper.

Atalhos: `Ctrl+K` busca um token, contrato ou tela, `Ctrl+F` filtra a lista, `Ctrl+1` a `Ctrl+4` abrem Pulse, Portfólio, Agente e Laboratório, e `F12` para tudo.

## Autoteste

Para ver o resultado em uma janela:

```powershell
.\BNB-Intelligence-App.exe --self-test
```

Para usar em scripts, sem janela de resultado. O código de saída é `0` se passou e `1` se falhou:

```powershell
$p = Start-Process .\BNB-Intelligence-App.exe -ArgumentList '--self-test-quiet' -Wait -PassThru
$p.ExitCode
```

O autoteste cobre os cálculos da simulação, os bloqueios de segurança, a leitura de respostas das fontes, a gravação dos dados e a montagem da tela. Ele não prova que as fontes externas estão no ar nem que uma estratégia funciona.

## Como as versões são publicadas

> **Atenção: merge na `main` pode ser uma publicação.** Um push na `main` que altere `src/`, `juntar.ps1`, `release-version.txt` ou `.github/workflows/publicar.yml` inicia o workflow [Publicar versao paper](.github/workflows/publicar.yml). Mudanças só neste README não publicam nada.

O workflow:

1. Junta os arquivos de `src/` em um único `Agent.cs`, compila no Windows e roda o autoteste, com limite de 20 segundos.
2. Assina o pacote com a chave RSA guardada no secret `BNB_RELEASE_SIGNING_KEY`.
3. Grava o canal na branch `updates`, em dois formatos com a mesma versão e a mesma chave:

| Arquivo | Para quem | Conteúdo |
|---|---|---|
| `update.json` | Atualizador antigo | Manifesto assinado e código em Base64, até **2 MiB** (2.097.152 bytes) |
| `v2/manifesto.json` e `v2/codigo-N.gz` | Atualizador 2 | Manifesto assinado e pequeno, e o código compactado, até **16 MiB** (16.777.216 bytes) |

Código acima de 2 MiB sai só no formato novo. O `update.json` fica parado na última versão que o atualizador antigo aceita, e a publicação só deixa isso acontecer se essa versão já trouxer o atualizador novo. Assim, quem passou meses sem abrir o programa ainda tem um caminho.

Para publicar, aumente o número em `release-version.txt` no mesmo pull request que altera o código. Se o número não for maior que o publicado, o workflow falha e nada chega aos usuários.

Quem usa o atualizador recebe a versão nova na próxima vez que abrir o aplicativo. O atualizador confere a assinatura, o hash e o número da versão, compila o código na própria máquina e roda o autoteste antes de trocar o programa. Se algo falhar, mantém a versão atual.

O pacote tem **um único arquivo de código**, por isso o `juntar.ps1` faz parte da publicação.

## Atualizador

[`downloads/BNB-AutoUpdater-Windows.zip`](downloads/BNB-AutoUpdater-Windows.zip) adiciona a atualização automática a uma instalação que já tenha `Agent.cs` e `iniciar.cmd`. Extraia na pasta do aplicativo e siga o `LEIA-PRIMEIRO.txt`. O ZIP também traz `Restaurar-versao.cmd`, que volta à versão anterior.

**Quem tem o atualizador antigo** pode trocar de dois jeitos. Os dados, a versão instalada e a configuração do canal não mudam:

- No programa, em **Configurações › Interface › Atualizador**. Ele confere o arquivo novo no seu computador, guarda o antigo e só então troca. `Restaurar-atualizador.cmd` desfaz.
- Com o programa fechado, extraindo o ZIP por cima e executando `Instalar.cmd`.

O código fica em `atualizador/`. Depois de mudar o `Atualizador.ps1`, rode `atualizador/embutir.ps1`, que o copia para `src/140-AtualizadorTexto.cs`, e atualize o ZIP. Testes conferem as três cópias.

A cópia do `Agent.cs` dentro do ZIP é antiga. Para compilar, use os arquivos de `src/`.

## Arquivos do repositório

| Caminho | Conteúdo |
|---|---|
| `src/` | Código do aplicativo e autoteste |
| `juntar.ps1` | Junta `src/` em um único `Agent.cs` para a publicação |
| `DESIGN-SYSTEM.md`, `UI-REDESIGN.md` | Regras visuais e mapa da interface |
| `docs/interface/` | Capturas com dados fictícios |
| `atualizador/` | Atualizador do Windows e a montagem do pacote publicado |
| `tests/` | Testes de falhas e de interface, compilados só na verificação de pull requests |
| `release-version.txt` | Número da versão a publicar |
| `.github/workflows/publicar.yml` | Compilação, teste, assinatura e publicação |
| `.github/workflows/verificar-atualizador.yml` | Testes do atualizador, com pacotes fictícios e servidor local |
| `.github/workflows/verificar.yml` | Compilação e testes em cada pull request, sem publicar |
| `ROADMAP.md`, `REVISAO-*.md` | Planejamento e notas de cada versão |
| `AGENTS.md`, `CLAUDE.md`, `docs/memoria/` | Memória do projeto, para pessoas e agentes de IA |
| `downloads/` | Atualizador para Windows |

Nunca envie ao repositório a chave de assinatura, o arquivo `.env` ou seu histórico de paper trading.
