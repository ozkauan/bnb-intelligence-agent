using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBIntelligence {
 // Round P2: Solana and Ethereum operate in Paper Mode beside BNB Chain. docs/memoria/CONTRACTS-P2.md explains who owns each part.
 // BNB Chain goes on with the engine V7.4, its wallets and its rules: nothing here is read by it, and nothing here writes in its wallets.
 // No key, no wallet of the person and no signature exists in this code: an operation is a line in a file.

 public static class StudiesP2 {
  // Positions = the quotes of what is already bought. It is always on, and asks nothing while no network has a position: turning a network off never abandons one.
  public const string Solana="operar_solana",Ethereum="operar_ethereum",Positions="posicoes_redes",Review="pos_operacao",After="depois_da_venda",Ideas="hipoteses";
  internal static readonly StudySwitch[] All={
   new StudySwitch{Key=Solana,Front="P2",Title="Operar na Solana (simulado)",Note="Scanner, auditoria, compras e vendas simuladas, com carteira própria. Desligar para as compras; as posições abertas seguem até a saída.",Asks=true},
   new StudySwitch{Key=Ethereum,Front="P2",Title="Operar na Ethereum (simulado)",Note="Scanner, auditoria, compras e vendas simuladas, com carteira própria. Desligar para as compras; as posições abertas seguem até a saída.",Asks=true},
   new StudySwitch{Key=Review,Front="P2",Title="Análise pós-operação",Note="Registra os motivos, os acertos e os erros de cada operação simulada, nas três redes. Não faz consultas.",Default=true},
   new StudySwitch{Key=After,Front="P2",Title="Preço depois da venda e das rejeitadas",Note="Segue por até 24 horas o que foi vendido ou rejeitado, com a sobra da cota. Liga junto com a rede no botão da tela Redes.",Asks=true},
   new StudySwitch{Key=Ideas,Front="P2",Title="Hipóteses de melhoria",Note="Testa alternativas ao lado da regra em vigor. Nunca muda uma regra. Não faz consultas."}};
  internal static readonly StudySwitch[] Hidden={new StudySwitch{Key=Positions,Front="P2-A",Title="Preço das posições das redes",Note="Cotações das posições simuladas abertas.",Asks=true,Default=true}};
  public static string Operate(string chain){if(chain==Chains.Solana)return Solana;if(chain==Chains.Ethereum)return Ethereum;throw new ArgumentException("esta rede nao opera no ciclo novo: "+chain);}
  public static bool Owns(string key){return All.Any(s=>s.Key==key)||Hidden.Any(s=>s.Key==key);}
  public static readonly string[] Networks={Chains.Solana,Chains.Ethereum};
 }

 // ---- Front B, the scanner. One object for each network. Everything but Fresh and Cross answers from the memory, at once.
 // A price of now. Price null = there is none, and Why says the reason: an old price is never returned as a new one.
 public sealed class NetPrice {public NetQuote Quote;public double? Price;public DateTime At;public string Origin,Why;public bool Ok{get{return ObservationResearch.Positive(Price)&&Why==null;}}}
 // One market that was found. Series = usable readings of this same market, oldest first, for the chart. Why = it has no usable price now. KnownMoney = what pays is the coin of the network or a dollar, and not another token.
 public sealed class NetSeen {public AssetKey Key;public NetQuote Quote;public DateTime Discovered;public DateTime? Created;public string From,Why;public bool KnownMoney;public NetQuote[] Series=new NetQuote[0];}
 public sealed class NetHealth {public string State,LastFault;public bool Working;public DateTime LastGood,PausedUntil;public int PerMinute,Known;
  // The nodes of the chain. Degraded = none answered for a minute, so nothing that depends on them may open a position. Silent = seconds since the last answer, null before the first question. NextTry = MinValue when nothing waits.
  public bool Degraded;public string ChainCause;public DateTime ChainLastGood,ChainNextTry;public double? ChainSilentSeconds;public NodeView[] Nodes=new NodeView[0];}
 public interface INetScanner {
  string Chain{get;}string Rules{get;} // Rules enters the cohort
  NetSeen[] Candidates();              // no filter of purchase: who decides is the cycle and the audit
  void Hold(AssetKey[] keys);          // what is in a position or in an order. Quoted about each 10 s, in its own thread and with its own part of the quota
  void Follow(AssetKey key,DateTime untilUtc,bool sold=false); // what was sold or rejected, with what is left of the quota. Heard in MarketFeed. A rejected one may be refused when there is no room, and what was sold never is
  NetPrice Price(AssetKey key);
  NetPrice Fresh(AssetKey key);        // waits for the internet: a new quote, before confirming a purchase
  NetPrice Cross(AssetKey key);        // waits for the internet: the price that the reserves of the chain give, the second source. Never the same source as Price. An empty pool has no price, and comes with Quote.RealUsd and DepthAt
  NetHealth Health();
 }

 // ---- Front C, the audit of security.
 public enum SafetyState {Waiting,Refused,Approved}
 public enum SafetyMark {Unknown,Failed,Passed}
 public sealed class SafetyCheck {public string Key,Title,Text,Source,Why;public double? Value;public SafetyMark State;public long? Block;public DateTime KnownAt;public bool Critical,StopsSale;} // StopsSale = with this, nobody can sell: the position is worth nothing
 public sealed class SafetyVerdict {
  public const int Minutes=5;public AssetKey Asset;public SafetyState State;public string Rules;public SafetyCheck[] Checks=new SafetyCheck[0];public string Creator;public string[] Reasons=new string[0];
  public double? MostTokens; // the smallest limit of one transaction or of one wallet that was read in the contract, in tokens. Null = none, or not read: the checks say which
  public DateTime KnownAt,ExpiresAt;public double? BuyTaxPct,SellTaxPct; // null = not known, and then nothing is bought. Creator = who made the contract, null when it is not known
  // What justifies leaving a position: a fact that was read. A missing reading is never here.
  public string[] Critical{get{return Checks.Where(c=>c.Critical&&c.State==SafetyMark.Failed).Select(c=>c.Title).ToArray();}}
  public bool Allows(AssetKey key,DateTime utc){return State==SafetyState.Approved&&Asset!=null&&Asset.Equals(key)&&KnownAt!=DateTime.MinValue&&utc>=KnownAt.AddMinutes(-1)&&utc<ExpiresAt&&BuyTaxPct.HasValue&&SellTaxPct.HasValue&&Checks.Length>0&&Checks.All(c=>c.State!=SafetyMark.Failed);}
 }
 public interface ISafetyDesk {
  string RulesOf(string chain);        // enters the cohort
  SafetyVerdict Audit(AssetKey key,NetQuote quote,StudyPriority priority); // waits for the internet. It never throws because of a source
  SafetyVerdict Last(AssetKey key);    // from the memory. Null = never audited
 }

 // ---- Front A, the cycle, tells what happened through TradeFeed (src/270), which front D owns.

 // Where the fronts find each other. Null = that front is not in this build, and then nothing is bought.
 public static class NetDesks {
  static readonly object gate=new object();static Dictionary<string,INetScanner> scanners=new Dictionary<string,INetScanner>(StringComparer.Ordinal);public static volatile ISafetyDesk Safety;
  public static void Register(INetScanner s){lock(gate){var copy=new Dictionary<string,INetScanner>(scanners,StringComparer.Ordinal);copy[s.Chain]=s;scanners=copy;}}
  public static INetScanner Scanner(string chain){INetScanner s;return scanners.TryGetValue(chain,out s)?s:null;}
  // What is held, by wallet. A network can have more than one, and the scanner keeps only one list: the last wallet to speak would take the quotes of the positions of the other.
  static readonly Dictionary<string,Dictionary<string,AssetKey[]>> held=new Dictionary<string,Dictionary<string,AssetKey[]>>(StringComparer.Ordinal);
  public static void Hold(INetScanner s,string wallet,AssetKey[] keys){
   lock(held){Dictionary<string,AssetKey[]> of;if(!held.TryGetValue(s.Chain,out of))held[s.Chain]=of=new Dictionary<string,AssetKey[]>();if(keys==null||keys.Length==0)of.Remove(wallet);else of[wallet]=keys;s.Hold(of.Values.SelectMany(x=>x).Distinct().ToArray());}
  }
  internal static void Reset(){lock(gate)scanners=new Dictionary<string,INetScanner>(StringComparer.Ordinal);lock(held)held.Clear();Safety=null;}
 }
}
