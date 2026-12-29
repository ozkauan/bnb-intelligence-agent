# Plano: nuvem, motor separado e outras redes

Atualizado em 28/12/2026. **É só um plano.** Nada daqui foi implementado, contratado ou autorizado. Cada etapa precisa de autorização própria do Kauan, e tudo continua em paper trading.

## Por que

O agente só observa enquanto o computador está ligado. As 72 horas seguidas nunca foram concluídas, e um sinal só pode ser medido no tempo em que foi gravado. Um motor que não depende da tela nem do computador resolve isso. Ele **não** melhora a estratégia: só dá mais observação.

## De onde se parte

Lido no código da 526:

| Fato | Consequência |
|---|---|
| Regras e cálculos (`03` a `08`, `10`, `12` a `17`, `37`, `70`) não citam a janela | Podem ir para uma biblioteca quase como estão |
| O ciclo do motor (`19`, `20`, `22` a `30`, `34`, `42`, `71`, `73`, `77` a `79`) está dentro de `partial class MainForm` | É a maior parte do trabalho |
| Entrada, stops e alvos são lidos direto dos campos da tela (`amount.Value`, `autoTP.Value`) | Precisam virar um objeto de parâmetros antes de qualquer separação |
| Scanner, monitor e ordens passam pela thread da tela | Sem tela, é preciso uma fila única de decisões que mantenha a mesma ordem |
| A trava contra duas cópias é um `Mutex` do Windows, com nome local | Impede duas cópias na mesma sessão do Windows. **Não** impede computador e servidor juntos |
| Carteiras são JSON com revisão e cópia anterior. O histórico só recebe acréscimos | O formato serve de base para a sincronização |
| O atualizador compila um arquivo só, em C# 5, com até 2 MiB no atualizador antigo e 16 MiB no novo | O programa do Windows continua assim. O motor do servidor tem entrega própria |
| Os testes já compilam e rodam no Mono, no Linux | As regras não dependem do Windows. Isso não prova o uso contínuo |

## Desenho proposto

```
 Núcleo (regras, custos, carteiras)      sem tela, sem rede, sem relógio próprio
   ├── Motor (ciclos, fontes, estudos)   processo sem janela, Windows ou Linux
   │     └── Banco central               um só escritor
   └── Interface Windows                 mostra e envia pedidos, não decide
```

- **Núcleo:** recebe capturas, parâmetros e a hora, e devolve decisões. Mesma entrada, mesma saída. É o que `--decisoes` já compara.
- **Motor:** um processo sem janela. Escrito para .NET moderno. O [.NET 10 tem suporte até 14/11/2028](https://dotnet.microsoft.com/en-us/platform/support/policy). O programa atual segue no .NET Framework 4.8, que acompanha o Windows.
- **Interface:** no modo local, usa o motor no mesmo processo, como hoje. No modo remoto, só lê e envia pedidos, e mostra a idade do último dado. Sem conexão, mostra "sem contato", nunca o último valor como atual.

## Etapas

Cada uma termina em algo útil e pode ser a última.

| # | Etapa | Entrega | Só avança se |
|---|---|---|---|
| N1 | Parâmetros fora da tela | Um objeto imutável com todos os parâmetros, montado pela tela a cada ciclo | `--decisoes` idêntico e mesma coorte, com prova registrada |
| N2 | Motor fora da janela | Classes do ciclo sem `MainForm`, com relógio e fila recebidos de fora | Igual, mais 72 h no Windows sem falha crítica |
| N3 | Motor sem janela no próprio computador | Um executável de console que lê uma **cópia** dos dados | Mesmas decisões da versão com tela sobre as mesmas capturas gravadas |
| N4 | Motor no Linux | O mesmo núcleo em .NET 10 | Mesmas decisões, com atenção a casas decimais, cultura e fuso |
| N5 | Banco e arrendamento | Banco central e trava entre máquinas | Testes de queda e de duas instâncias aprovados |
| N6 | Servidor em observação | Só coleta e Shadow. **Sem carteira principal** | 7 dias seguidos, custo e consumo medidos |
| N7 | Servidor como motor principal | O computador vira interface | Autorização do Kauan e coorte própria |

N1 e N2 alteram arquivos de decisão mesmo sem alterar regras. Por isso entram sozinhas, sem outra mudança junto, em uma versão própria.

## Funcionar 24 horas e voltar sozinho

- O sistema reinicia o motor se ele cair ou travar. No Linux, o `systemd` recebe um [sinal de vida do programa](https://man.archlinux.org/man/sd_notify.3.en). O sinal só é enviado quando o **monitor de posições** terminou uma volta, e não apenas porque o processo existe.
- Toda ordem simulada tem um identificador criado antes de gravar. Repetir a gravação não repete a compra.
- Ao voltar, a ordem é: abrir o banco, conferir a carteira, buscar cotação nova das posições, avaliar saídas e só então liberar entradas.
- **O tempo parado é uma lacuna registrada.** Não se inventa o preço que passou nem se executa um stop com hora retroativa. A coleta perdida fica "não medida".
- Queda, reinício e lacuna acima do limite encerram as 72 horas seguidas, como hoje. Ver [VALIDATION](VALIDATION.md).
- Avisos de queda dependem da proposta P13 do [ROADMAP](../../ROADMAP.md#propostas-futuras).

## Nunca dois motores ao mesmo tempo

Um arrendamento no banco central, por carteira e por rede:

1. O motor pede a posse por um prazo curto e a renova. Cada posse nova recebe um **número maior** que o anterior.
2. Toda gravação de carteira leva esse número. O banco recusa um número antigo. É isso que protege quando uma máquina trava, perde a posse e volta achando que ainda manda.
3. Quem não consegue renovar para de abrir e fechar posições antes de o prazo vencer, e vira só leitura.
4. O prazo usa a hora do banco, nunca a de cada máquina.
5. Sem contato com o banco, ninguém assume. Preferimos ficar parados a ter duas carteiras.

A passagem do computador para o servidor é manual: fechar o motor local, conferir a revisão da carteira, transferir a posse e abrir no outro lado. O `Mutex` atual continua como segunda proteção.

## Sincronizar computador e servidor

- **Um só dono por dado.** Carteira, ordens e decisões pertencem ao motor que tem a posse. O outro lado recebe cópia e não edita.
- O histórico viaja como lista de acréscimos numerados, com hash. Reenviar o mesmo trecho não duplica nada, e um buraco na numeração aparece.
- Conflito nunca é resolvido pela data mais nova. As duas versões ficam guardadas e a carteira para até alguém decidir.
- A primeira transferência usa uma **cópia** da pasta de dados. A pasta original não é tocada, e a volta para o modo local é testada antes.
- Conexão cifrada, sem porta aberta para a internet, com chave por dispositivo que possa ser cancelada. Nenhum dado passa pelo GitHub.

## Banco central

| Opção | Quando serve |
|---|---|
| SQLite | N3 a N6, com um motor em uma máquina. Sem serviço para manter |
| PostgreSQL no mesmo servidor | N7, com a posse e leituras de mais de um lugar |

**Recomendação:** começar com SQLite atrás de uma camada pequena de gravação e trocar só na N7. Capturas de treino não vão para o banco: ficam em arquivos por dia, com hash, como o conjunto da frente D. Cópia diária fora do servidor, e a **restauração é testada**, não só a cópia.

## Aprendizado de máquina

- **Offline:** o treino roda fora do motor, sobre arquivos congelados, e nunca no servidor que cuida de posições.
- A separação é por data. O período de validação não é usado para escolher o modelo. Ver [ROADMAP](../../ROADMAP.md#dados-reservados-para-validação).
- Todo modelo tem versão, conjunto de dados com hash, lista de características e resultado contra uma regra simples. Sem ganhar da regra simples, não avança.
- **Primeiro em Shadow:** o motor grava a nota do modelo e não a lê. Falha ou demora do modelo não atrasa nada.
- O modelo nunca altera regra de risco nem autoriza operação (decisão K9). Mudar isso exigiria outra decisão do Kauan, coorte nova e amostra própria.
- Não começa antes de o relatório de prontidão da frente D dizer que há dados suficientes.

## Outras redes

Cada rede é um agente próprio que divide o núcleo, e **não** a calibração. Carteira, coorte, custos, estratégias, limites e estatísticas são separados. Resultado de uma rede não valida outra.

| | BNB Chain | Base | Ethereum | Solana |
|---|---|---|---|---|
| Endereços e contratos | EVM | EVM | EVM | Outro modelo de contas e programas |
| Reaproveita a leitura de eventos | Já existe | Em parte | Em parte | Não |
| Custo a calibrar | Gas baixo | Gas da rede mais a parte da Ethereum | Gas alto, que pode inviabilizar entrada de US$ 5 | Taxa, prioridade e aluguel de conta |
| Quando a leitura é definitiva | Medida pelo agente | [Cerca de 20 minutos](https://docs.base.org/base-chain/network-information/transaction-finality.md) até a confirmação final na Ethereum | A pesquisar | [Cerca de 150 ms](https://solana.com/developers/docs/defi/finality.md) desde outubro de 2026 |
| Fonte de segurança do token | GoPlus e Honeypot.is | A conferir | A conferir | Regras próprias, como poder de emitir e congelar |

**Ordem sugerida:** Base, depois Ethereum só para medir custo, e Solana por último, porque exige leitura e auditoria novas. Nenhuma começa antes de a BNB Chain ter resposta sobre vantagem. Abrir outra rede com uma estratégia que não se provou só multiplica a dúvida.

O contrato da rodada P0 já guarda a rede junto do endereço (`AssetKey`), para que dados novos não precisem ser refeitos.

## Custo e hospedagem

Consultado em 28/12/2026. Preços mudam: confira antes de decidir. **Nada foi contratado.**

| Opção | Custo | Ponto de atenção |
|---|---|---|
| Computador do Kauan sempre ligado | Energia | Queda de luz, internet e reinício do Windows |
| [Oracle, camada gratuita](https://docs.oracle.com/en-us/iaas/Content/FreeTier/resourceref.htm) | Zero, até 2 núcleos Arm e 12 GB | Exige conta. Pode recuperar máquinas ociosas: menos de 20% de CPU, rede e memória em 7 dias, que é o perfil deste agente |
| [Hetzner CX23 ou CAX11](https://docs.hetzner.com/general/infrastructure-and-availability/price-adjustment/) | € 5,49 ou € 5,99 por mês, sem imposto nem IPv4 | Exige conta e pagamento. Os preços subiram em 2026 |

O tamanho necessário **não foi medido**. A N3 mede memória, CPU, disco e consultas antes da escolha. Um IP de servidor também pode receber limites diferentes das fontes gratuitas, e isso se mede na N6.

## Riscos principais

| Risco | Proteção |
|---|---|
| Duas carteiras divergentes | Posse numerada, um só escritor e parada quando há dúvida |
| Separar o motor muda decisões sem ninguém notar | `--decisoes` idêntico em cada etapa e coorte nova quando não houver prova |
| Misturar amostras do computador e do servidor | Coorte própria no servidor, porque atraso e fontes são outros |
| Servidor invadido | Sem chave privada nem carteira real, acesso só por chave e nenhuma porta pública |
| Dependência de um fornecedor | Um executável, arquivos comuns e restauração testada em outra máquina |

## Decisões que são do Kauan

Quando chegar a hora: autorizar N1 e N2 como próxima versão, escolher onde hospedar, criar a conta e aceitar o custo, e decidir quando o servidor passa a ser o motor principal.
