using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 // What a change of version means for the validation.
 public enum Change {Same,Compatible,Recount,NewCohort,Unknown}

 // ---- Explicit compatibility between builds. Neither the number of the build nor a description proves that two builds decide alike.
 // Each part of the program has the hash of its own source files. A test recomputes the hashes from src/ and fails when a file changed and this table did not,
 // or when a new file has no part. So a build can only call itself equal in a part when the code of that part is the same, character by character.
 public static class Compatibility {
  public const int Rules=1; // version of the judgement below, stored in every mark
  // decisao = entries, exits, stops, sizes, risk, costs, quotes and filters. A file that mixes this with anything else is here: when in doubt, it decides.
  // validacao = how the valid time is counted. estudo = Shadow, laboratories and social studies. registro = logs, history and exports. interface = what is only shown.
  public const string Decision="decisao",Counting="validacao",Study="estudo",Record="registro",Interface="interface";
  public static readonly Dictionary<string,string> Files=new Dictionary<string,string>{
   {Decision,"03 04 05 06 07 08 10 12 13 14 15 16 17 19 20 22 23 24 25 26 27 28 29 30 34 37 42 45 70 71 73 77 78 79 84-RelogioMundial 162 182 183 184 185 240 241 242 243 244 245 246 247 248 249 250 251 252 253 254 255 256 257 258 259"},
   {Counting,"75"},
   {Study,"02 09 11 31 33 35 36 38 39 41 43 44 69 80 81 83-Rejeicoes 84-CotaExperimental 84-JanelaRejeicoes 85 86 87 88 97 98 100 101 102 103 104 105 106 107 108 109 111 112 113 114 115 116 117 118 119 121 122 123 124 125 126 127 128 129 131 132 133 134 135 136 137 138 139 150 151 152 153 154 155 156 157 158 159 160 161 163 164 165 166 167 168 169 170 171 172 173 174 175 176 177 178 179 180 181 186 187 188 189 190 191 192 193 194 195 196 197 198 199 200 201 202 203 204 205 206 207 208 209 210 211 212 213 214 215 216 217 218 219 220 221 222 223 224 225 226 227 228 229 230 231 232 233 234 235 236 237 238 239 260 261 262 263 264 265 266 267 268 269 270 271 272 273 274 275 276 277 278 279 280 281 282 283 284 285 286 287 288 289 290 291 292 293 294 295 296 297 298 299 300 301 302 303 304 305 306 307 308 309 310 311 312 313 314 315 316 317 318 319"},
   {Record,"01 18 32 40 72 74 83-RastroTela 90 95 96 99"},
   {Interface,"21 46 47 48 49 50 51 52 53 54 55 56 57 58 59 60 61 62 63 64 65 66 67 68 76 82 89 91 92 93 94 140 141 142"}};
  // Parts of this build. Update with: Testes.exe --contrato
  // The decision code of build 529 with one more screen in 22. Changing this line says that --decisoes is still equal to build 529 with every option of EngineLab off: run it before.
  internal const string Round="09f173ac4c653056"; // build 530: do not retarget the historical proofs
  internal const string P21Decision="8c8f6201c36f07bf";
  public static readonly Dictionary<string,string> Current=new Dictionary<string,string>{
   {Decision,P21Decision},{Counting,"18823eeb06489e39"},{Study,"e5e2749361b5dcd5"}};
  // Builds published before this table existed, computed from their commits.
  internal static readonly Dictionary<string,Dictionary<string,string>> Published=new Dictionary<string,Dictionary<string,string>>{
   {"524",new Dictionary<string,string>{{Decision,"0e3f0802ac22810f"},{Counting,"b8e38dd6bcd3e7d0"},{Study,"eb5deab5f3e41f35"}}}, // b8c8de2
   {"525",new Dictionary<string,string>{{Decision,"cc1dafadfd4059be"},{Counting,"b8e38dd6bcd3e7d0"},{Study,"eb5deab5f3e41f35"}}}, // 0120187
   {"526",new Dictionary<string,string>{{Decision,"e40193a7311eaaef"},{Counting,"18823eeb06489e39"},{Study,"012cf2bfe8837a00"}}}, // c0e001a
   {"527",new Dictionary<string,string>{{Decision,"10463bed6ef8e08c"},{Counting,"18823eeb06489e39"},{Study,"f700f3166a3e787c"}}}, // 09ec19d
   {"528",new Dictionary<string,string>{{Decision,"10463bed6ef8e08c"},{Counting,"18823eeb06489e39"},{Study,"29015836216eb2ca"}}}, // 6e894f9
   {"529",new Dictionary<string,string>{{Decision,"e124a26040754603"},{Counting,"18823eeb06489e39"},{Study,"98df9f987cdace5b"}}}, // 1551b71
   {"530",new Dictionary<string,string>{{Decision,Round},{Counting,"18823eeb06489e39"},{Study,"0aedd826372b6ee2"}}} // 1a28350
  };
  // A change of code that was proven to keep the result. It joins two exact hashes of one part, with the proof. Without a line here, a different hash is a different part.
  public sealed class Proof {public string Part,From,To,Evidence;}
  const string Screens="rodada P2: 14 guarda o preco do BNB das respostas que ja chegam, so para as telas. 22 mostra a rede escolhida. 24, 77, 250 e 252 trazem a opcao relogio_protegido, desligada: sem ela, um relogio que volta so e registrado. Comparacao com a build 529: 84.076 linhas de decisao iguais.";
  const string Later="rodada P1.1: as correcoes que mudam decisoes ficam em EngineLab, desligadas, e desligadas nao entram na chave. Com tudo desligado, as mesmas 84.076 linhas de decisao da build 527. Ligada, cada opcao muda a chave e abre outra coorte.";
  // The exact decision fingerprint below was compared with the published 530 by CI.
  // The subsequent wallet/legacy fixes change only interface, study and record files.
  const string P21Evidence="P2.1: arquivos 22 e 23 mudam selecao, navegacao e exibicao/eventos. CI 53347422579, head 14beb297 (decisao 8c8f6201c36f07bf): 84.076 linhas BNB identicas com/sem estudos e comparacao com main 530 identica. O hash de decisao permanece o mesmo nesta correcao. Nao prova equivalencia dos motores Solana/Ethereum.";
  const string P21Chain="Prova composta, sem novo replay direto desta origem: a prova historica acima liga esta origem ao hash 09f173ac4c653056 da 530; deste hash ate 8c8f6201c36f07bf, "+P21Evidence;
  public static readonly Proof[] Proofs={
   new Proof{Part=Decision,From="cc1dafadfd4059be",To="e40193a7311eaaef",Evidence="19 e 25 so ligam o acompanhamento das rejeicoes (Shadow). Comparacao com a build 525: 12.000 tokens em 4 carteiras e 1.954 operacoes, 84.076 linhas iguais."},
   new Proof{Part=Decision,From="e40193a7311eaaef",To="10463bed6ef8e08c",Evidence="13, 14 e 15: a recusa que voltaria igual deixa de ser repetida, e os registros ganham a causa e as horas do bloco. O motor recebe a mesma leitura e, na recusa que voltaria igual, a mesma falha cerca de 1,4 s antes (testes \"rpc agente\" e \"rpc causas\"). A prova da cadeia nao e gravada, e a quarentena com gravacao, reabertura e fuso de Sao Paulo tem a mesma saida no codigo da 526 (\"horarios quarentena\"). Comparacao com a build 526: 84.076 linhas de decisao iguais."},
   new Proof{Part=Decision,From="cc1dafadfd4059be",To="10463bed6ef8e08c",Evidence="as duas mudancas acima, juntas: as mesmas 84.076 linhas de decisao na build 525, na 526 e aqui."},
   new Proof{Part=Decision,From="cc1dafadfd4059be",To=Round,Evidence=Later},
   new Proof{Part=Decision,From="e40193a7311eaaef",To=Round,Evidence=Later},
   new Proof{Part=Decision,From="10463bed6ef8e08c",To=Round,Evidence=Later},
   new Proof{Part=Decision,From="a1e2ab0af3f1c33d",To=Round,Evidence="interface ZIKAO: 19, 22 e 23 mudam o titulo, a montagem e a pintura das telas, o rodape com a lista de decisoes e posicoes, e a faixa de precos atrasados. Em 22, ligar o monitor de saidas tambem apaga a marca de emergencia (emergency=false), como o scanner e o Auto Paper ja faziam: ela so escolhe o texto do estado do agente, e nenhuma regra a le. Comparacao com a rodada P1.1 (4560645), sem a interface: 84.076 linhas de decisao iguais."},
   new Proof{Part=Decision,From="035848323cb94315",To=Round,Evidence=Screens},
   new Proof{Part=Decision,From="e124a26040754603",To=Round,Evidence="rodada P2: 22 so ganha a tela Redes e a escolha da rede nas outras. Solana e Ethereum tem ciclo, carteira e arquivos proprios, e o motor nao le nada deles. Comparacao com a build 529: 84.076 linhas de decisao iguais."},
   new Proof{Part=Decision,From=Round,To=P21Decision,Evidence=P21Evidence},
   new Proof{Part=Decision,From="cc1dafadfd4059be",To=P21Decision,Evidence=P21Chain},
   new Proof{Part=Decision,From="e40193a7311eaaef",To=P21Decision,Evidence=P21Chain},
   new Proof{Part=Decision,From="10463bed6ef8e08c",To=P21Decision,Evidence=P21Chain},
   new Proof{Part=Decision,From="a1e2ab0af3f1c33d",To=P21Decision,Evidence=P21Chain},
   new Proof{Part=Decision,From="035848323cb94315",To=P21Decision,Evidence=P21Chain},
   new Proof{Part=Decision,From="e124a26040754603",To=P21Decision,Evidence=P21Chain},
   new Proof{Part=Counting,From="b8e38dd6bcd3e7d0",To="18823eeb06489e39",Evidence="com o relógio certo, 300 sequências aleatórias de batidas, falhas e quedas dão as mesmas paradas, os mesmos trechos e as mesmas horas que a contagem da 525 (teste \"526 contagem igual a da 525\"). A nova só acrescenta o contador que não segue o relógio e a pausa em atualização compatível."}
  };

  public static string PartOf(string file){
   foreach(var p in Files)if(p.Value.Split(' ').Any(x=>x.Contains("-")?file.StartsWith(x+".",StringComparison.Ordinal):file.StartsWith(x+"-",StringComparison.Ordinal)))return p.Key;return null;
  }
  // Line ends, the mark at the start of the file and the number of the build are not part of the rules.
  public static string HashOf(IEnumerable<KeyValuePair<string,string>> files){
   return History.Hash(string.Join("\n",files.OrderBy(f=>f.Key,StringComparer.Ordinal).Select(f=>f.Key+"\n"+Regex.Replace(f.Value.TrimStart('\uFEFF').Replace("\r",""),"BuildNumber=\"\\d+\"","BuildNumber=\"\"").TrimEnd())));
  }
  // The parts of an earlier build: the ones it recorded itself, or the ones computed from its published code.
  public static Dictionary<string,string> Known(string build,Dictionary<string,string> recorded=null){Dictionary<string,string> p;return recorded!=null&&recorded.Count>0?recorded:build!=null&&Published.TryGetValue(build,out p)?p:null;}

  public sealed class Verdict {
   public Change Change;public string Why;public string[] Different=new string[0];
   public bool KeepsCohort{get{return Change==Change.Same||Change==Change.Compatible||Change==Change.Recount;}}
   public bool KeepsTime{get{return Change==Change.Same||Change==Change.Compatible;}}
   public string Label{get{switch(Change){case Change.Same:return "mesma versão";case Change.Compatible:return "compatível, a validação continua";case Change.Recount:return "mesma coorte, tempo válido recomeça";case Change.NewCohort:return "nova coorte";default:return "nova coorte, compatibilidade não provada";}}}
  }
  static string Name(string part){return part==Decision?"decisões, custos e cotações":part==Counting?"contagem do tempo válido":part==Study?"estudos sombra e laboratórios":part;}
  // before = null means that the earlier parts are not known.
  public static Verdict Judge(RunContext before,Dictionary<string,string> partsBefore,RunContext after,Dictionary<string,string> partsAfter,Proof[] proofs=null){
   proofs=proofs??Proofs;
   if(before==null||string.IsNullOrEmpty(before.Build))return new Verdict{Change=Change.Unknown,Why="Não há registro da versão anterior."};
   if(before.Engine!=after.Engine)return new Verdict{Change=Change.NewCohort,Why="O motor mudou de "+(before.Engine==""?"desconhecido":before.Engine)+" para "+after.Engine+"."};
   if(string.IsNullOrEmpty(before.Config))return new Verdict{Change=Change.Unknown,Why="Os parâmetros da versão anterior não foram registrados."};
   if(before.Config!=after.Config)return new Verdict{Change=Change.NewCohort,Why="Os parâmetros do agente mudaram."};
   if(partsBefore==null||!partsBefore.ContainsKey(Decision))return new Verdict{Change=Change.Unknown,Why="O código de decisão da build "+before.Build+" não tem identificação registrada."};
   var notes=new List<string>();var changed=new List<string>();
   foreach(var part in new[]{Decision,Counting,Study}){
    string a,b;partsBefore.TryGetValue(part,out a);partsAfter.TryGetValue(part,out b);if(a==b&&a!=null)continue;var proof=a==null||b==null?null:proofs.FirstOrDefault(p=>p.Part==part&&p.From==a&&p.To==b);
    if(proof!=null)notes.Add("Mudança em "+Name(part)+" com equivalência provada: "+proof.Evidence);else changed.Add(part);
   }
   string proven=notes.Count==0?"":" "+string.Join(" ",notes);var different=changed.ToArray();
   if(changed.Contains(Decision))return new Verdict{Change=Change.NewCohort,Different=different,Why="O código de "+Name(Decision)+" mudou e não há prova de equivalência."+proven};
   if(changed.Contains(Counting))return new Verdict{Change=Change.Recount,Different=different,Why="O código de decisão é igual. A regra da contagem mudou sem prova de equivalência, então só o tempo válido recomeça."+proven};
   if(before.Build==after.Build&&different.Length==0&&notes.Count==0)return new Verdict{Change=Change.Same,Why="Mesma build e mesmos parâmetros."};
   return new Verdict{Change=Change.Compatible,Different=different,Why="O código de decisão e os parâmetros são iguais aos da build "+before.Build+"."+(changed.Contains(Study)?" Os estudos sombra mudaram e não são comparados com os anteriores.":"")+proven};
  }
  // Equal conditions give the same name, so going back to earlier parameters goes back to the cohort they belong to.
  public static string CohortId(RunContext run,Dictionary<string,string> parts){return run.Engine+"-"+History.Hash(run.Engine+"|"+run.Config+"|"+parts[Decision],8);}
 }
}
