// Vetores de regressão do ensaio BNB 46, em C# 5. Só biblioteca padrão: sem JSON, sem tela, sem rede e sem disco.
// Copiado do laboratório 46 do Claude Duet (30/12/2026). Mudou só este cabeçalho e o acesso aos dados, que os testes de tests/Integridade46.cs também leem.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BNBEnsaio46 {
 public sealed class LivroConflito:Exception {public LivroConflito(string why):base(why){}}

 // Livro independente: dinheiro em centavos (long) e quantidade em decimal. Não chama nenhuma conta do aplicativo.
 public sealed class LivroCentavos {
  sealed class Aberta {public string Ca;public decimal Quantidade;public long Custo;}
  readonly Dictionary<string,Aberta> posicoes=new Dictionary<string,Aberta>(StringComparer.Ordinal);readonly Dictionary<string,string> vistos=new Dictionary<string,string>(StringComparer.Ordinal);bool aberto;
  public long Caixa,Pnl;public int Operacoes;
  public int Posicoes{get{return posicoes.Count;}}
  public long CustoAberto{get{return posicoes.Values.Sum(p=>p.Custo);}}
  public decimal Quantidade{get{return posicoes.Values.Sum(p=>p.Quantidade);}}
  static decimal D(string s){return decimal.Parse(s,NumberStyles.Float,CultureInfo.InvariantCulture);}
  static long L(string s){return long.Parse(s,CultureInfo.InvariantCulture);}
  // tipo|id|posição|contrato|valor|quantidade|fração|custo. Falso = repetição idêntica, ignorada.
  public bool Aplicar(string evento){
   var c=evento.Split('|');string antes;if(vistos.TryGetValue(c[1],out antes)){if(antes!=evento)throw new LivroConflito("mesmo identificador com conteúdo diferente");return false;}
   if(c[0]=="abertura"){if(aberto)throw new LivroConflito("segunda abertura");aberto=true;Caixa=L(c[4]);}
   else if(c[0]=="compra")Compra(c[2],c[3],L(c[4]),D(c[5]));else if(c[0]=="venda")Venda(c[2],L(c[4]),D(c[5]),D(c[6]),L(c[7]));else throw new LivroConflito("tipo desconhecido");
   vistos[c[1]]=evento;return true;
  }
  void Compra(string id,string ca,long valor,decimal quantidade){
   if(!aberto||posicoes.ContainsKey(id)||posicoes.Values.Any(p=>p.Ca==ca)||valor<=0||valor>Caixa||quantidade<=0)throw new LivroConflito("compra inválida");
   Caixa-=valor;Operacoes++;posicoes[id]=new Aberta{Ca=ca,Quantidade=quantidade,Custo=valor};
  }
  void Venda(string id,long valor,decimal quantidade,decimal fracao,long custo){
   Aberta p;if(!posicoes.TryGetValue(id,out p))throw new LivroConflito("venda sem posição");bool total=fracao==1m;
   if(quantidade<=0||quantidade>p.Quantidade||total!=(quantidade==p.Quantidade)||valor<0)throw new LivroConflito("venda inválida");
   long baixa=total?p.Custo:(long)Math.Round(p.Custo*fracao,0,MidpointRounding.ToEven);if(baixa!=custo)throw new LivroConflito("custo baixado difere do livro");
   Caixa+=valor;Pnl+=valor-baixa;Operacoes++;p.Quantidade-=quantidade;p.Custo-=baixa;if(total)posicoes.Remove(id);
  }
 }

 public static class VetoresLivro {
  // Mesma regra pública de PaperMath.Buy e PaperMath.Sell, em decimal, com os custos do ensaio: gás 0,06, taxa 0,8%, desvio 1%, impostos 1% e liquidez 50.000.
  const decimal Gas=0.06m,Taxa=0.8m,Resto=0.99m,Lado=25000m;
  public static decimal Comprado(long centavos,decimal preco){decimal a=centavos/100m,n=Math.Max(0m,a-Gas-a*Taxa/100m)*Resto*Resto;return Math.Round(n*(1m-n/(Lado+n))/preco,18,MidpointRounding.ToEven);}
  public static long Recebido(decimal quantidade,decimal preco){decimal b=quantidade*preco,v=Math.Max(0m,b*(1m-b/(Lado+b))*Resto*Resto-b*Taxa/100m-Gas);return (long)Math.Round(v*100m,0,MidpointRounding.ToEven);}

  // Janelas de 72 horas: só uma atualização compatível, com fechamento normal e pausa de até 30 minutos, continua a seguida.
  public static long Seguida(bool fechouBem,int pausa,string troca,long antes){return fechouBem&&troca=="compativel"&&pausa<=1800?antes:0;}
  public static long Acumulada(string troca,long antes){return troca=="nova_coorte"||troca=="recontagem"?0:antes;}

  public static List<string> Rodar(){
   var falhas=new List<string>();var inv=CultureInfo.InvariantCulture;
   foreach(var c in Contas){decimal x=decimal.Parse(c[1],NumberStyles.Float,inv),p=decimal.Parse(c[2],NumberStyles.Float,inv);
    bool ok=c[0]=="compra"?Comprado((long)x,p)==decimal.Parse(c[3],NumberStyles.Float,inv):Recebido(x,p)==long.Parse(c[3],inv);if(!ok)falhas.Add("conta "+string.Join(" ",c));}
   foreach(var s in Sequencias){string veio;try{var l=new LivroCentavos();foreach(var e in s.Skip(2))l.Aplicar(e);
     var q=s[1]=="CONFLITO"?-1m:decimal.Parse(s[1].Split('|')[4],NumberStyles.Float,inv);veio=string.Join("|",new[]{l.Caixa.ToString(inv),l.Posicoes.ToString(inv),l.CustoAberto.ToString(inv),l.Pnl.ToString(inv),q==l.Quantidade?s[1].Split('|')[4]:l.Quantidade.ToString(inv),l.Operacoes.ToString(inv)});}
    catch(LivroConflito){veio="CONFLITO";}if(veio!=s[1])falhas.Add("sequência "+s[0]+": "+veio+" em vez de "+s[1]);}
   foreach(var j in Janelas){bool bem=j[0]=="sim";int pausa=int.Parse(j[1],inv);if(Seguida(bem,pausa,j[2],36030)!=long.Parse(j[3],inv)||Acumulada(j[2],72030)!=long.Parse(j[4],inv))falhas.Add("janela "+string.Join(" ",j));}
   return falhas;
  }
  // DADOS: gerado por codigo/gerar.py. Não editar à mão.
  internal static readonly string[][] Contas={
   new[]{"compra","500","0.0004","12003.919051951687701573"},
   new[]{"compra","500","1","4.801567620780675081"},
   new[]{"compra","1","1","0E-18"},
   new[]{"compra","6","0.5","0E-18"},
   new[]{"compra","501","0.000000123","39116150.200534274586523896"},
   new[]{"compra","100000","3.7","252.921257399454249763"},
   new[]{"venda","12003.919051951687701573","0.0006","694"},
   new[]{"venda","6001.9595259758438507865","0.0006","344"},
   new[]{"venda","6001.9595259758438507865","0.00048","274"},
   new[]{"venda","12003.919051951687701573","0.0003","344"},
   new[]{"venda","12003.919051951687701573","0.000001","0"},
   new[]{"venda","0.5","1","43"}};
  // nome; esperado (caixa|posições|custo aberto|pnl|quantidade|operações, ou CONFLITO); eventos: tipo|id|posição|contrato|valor|quantidade|fração|custo
  internal static readonly string[][] Sequencias={
   new[]{"compra",
    "29500|1|500|0|12003.919051951687701573|1",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||"},
   new[]{"compra e meia venda",
    "29844|1|250|94|6001.9595259758438507865|2",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|250"},
   new[]{"compra, meia venda e encerramento",
    "30118|0|0|118|0|3",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|250",
    "venda|pos-1/venda/2|pos-1|0xf1c71c100000000000000000000000000000f1c7|274|6001.9595259758438507865|1|250"},
   new[]{"compra repetida, igual",
    "29500|1|500|0|12003.919051951687701573|1",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||"},
   new[]{"meia venda repetida, igual",
    "29844|1|250|94|6001.9595259758438507865|2",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|250",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|250"},
   new[]{"encerramento repetido, igual",
    "30118|0|0|118|0|3",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|250",
    "venda|pos-1/venda/2|pos-1|0xf1c71c100000000000000000000000000000f1c7|274|6001.9595259758438507865|1|250",
    "venda|pos-1/venda/2|pos-1|0xf1c71c100000000000000000000000000000f1c7|274|6001.9595259758438507865|1|250"},
   new[]{"meia venda repetida com outro valor",
    "CONFLITO",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|250",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|345|6001.9595259758438507865|0.5|250"},
   new[]{"duas vendas da mesma fração com identificadores diferentes",
    "CONFLITO",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|554|12003.919051951687701573|1|500",
    "venda|outra|pos-1|0xf1c71c100000000000000000000000000000f1c7|554|12003.919051951687701573|1|500"},
   new[]{"segunda compra com a posição aberta",
    "CONFLITO",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "compra|pos-2/compra|pos-2|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||"},
   new[]{"venda sem compra",
    "CONFLITO",
    "abertura|abertura|||30000|||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|250"},
   new[]{"venda maior que a posição",
    "CONFLITO",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|694|12004.919051951687701573|1|500"},
   new[]{"custo baixado errado",
    "CONFLITO",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|249"},
   new[]{"custo ímpar dividido ao meio",
    "30119|0|0|119|0|3",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|501|12028.216186664289435356||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|345|6014.1080933321447176780|0.5|250",
    "venda|pos-1/venda/2|pos-1|0xf1c71c100000000000000000000000000000f1c7|275|6014.1080933321447176780|1|251"},
   new[]{"perda total: venda por zero",
    "29500|0|0|-500|0|2",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|0|12003.919051951687701573|1|500"},
   new[]{"reabertura da posição depois do encerramento",
    "29618|1|500|118|12003.919051951687701573|4",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||",
    "venda|pos-1/venda/1|pos-1|0xf1c71c100000000000000000000000000000f1c7|344|6001.9595259758438507865|0.5|250",
    "venda|pos-1/venda/2|pos-1|0xf1c71c100000000000000000000000000000f1c7|274|6001.9595259758438507865|1|250",
    "compra|pos-2/compra|pos-2|0xf1c71c100000000000000000000000000000f1c7|500|12003.919051951687701573||"},
   new[]{"compra maior que o caixa",
    "CONFLITO",
    "abertura|abertura|||30000|||",
    "compra|pos-1/compra|pos-1|0xf1c71c100000000000000000000000000000f1c7|30001|720665.027945366245794409||"}};
  // fechou bem; pausa em segundos; tipo da troca; seguida esperada; acumulada esperada (antes: 36.030 e 72.030)
  internal static readonly string[][] Janelas={
   new[]{"sim","60","mesma","0","72030"},
   new[]{"sim","60","compativel","36030","72030"},
   new[]{"sim","60","recontagem","0","0"},
   new[]{"sim","60","nova_coorte","0","0"},
   new[]{"sim","1740","mesma","0","72030"},
   new[]{"sim","1740","compativel","36030","72030"},
   new[]{"sim","1740","recontagem","0","0"},
   new[]{"sim","1740","nova_coorte","0","0"},
   new[]{"sim","1799","mesma","0","72030"},
   new[]{"sim","1799","compativel","36030","72030"},
   new[]{"sim","1799","recontagem","0","0"},
   new[]{"sim","1799","nova_coorte","0","0"},
   new[]{"sim","1800","mesma","0","72030"},
   new[]{"sim","1800","compativel","36030","72030"},
   new[]{"sim","1800","recontagem","0","0"},
   new[]{"sim","1800","nova_coorte","0","0"},
   new[]{"sim","1801","mesma","0","72030"},
   new[]{"sim","1801","compativel","0","72030"},
   new[]{"sim","1801","recontagem","0","0"},
   new[]{"sim","1801","nova_coorte","0","0"},
   new[]{"sim","1860","mesma","0","72030"},
   new[]{"sim","1860","compativel","0","72030"},
   new[]{"sim","1860","recontagem","0","0"},
   new[]{"sim","1860","nova_coorte","0","0"},
   new[]{"nao","60","mesma","0","72030"},
   new[]{"nao","60","compativel","0","72030"},
   new[]{"nao","60","recontagem","0","0"},
   new[]{"nao","60","nova_coorte","0","0"},
   new[]{"nao","1740","mesma","0","72030"},
   new[]{"nao","1740","compativel","0","72030"},
   new[]{"nao","1740","recontagem","0","0"},
   new[]{"nao","1740","nova_coorte","0","0"},
   new[]{"nao","1799","mesma","0","72030"},
   new[]{"nao","1799","compativel","0","72030"},
   new[]{"nao","1799","recontagem","0","0"},
   new[]{"nao","1799","nova_coorte","0","0"},
   new[]{"nao","1800","mesma","0","72030"},
   new[]{"nao","1800","compativel","0","72030"},
   new[]{"nao","1800","recontagem","0","0"},
   new[]{"nao","1800","nova_coorte","0","0"},
   new[]{"nao","1801","mesma","0","72030"},
   new[]{"nao","1801","compativel","0","72030"},
   new[]{"nao","1801","recontagem","0","0"},
   new[]{"nao","1801","nova_coorte","0","0"},
   new[]{"nao","1860","mesma","0","72030"},
   new[]{"nao","1860","compativel","0","72030"},
   new[]{"nao","1860","recontagem","0","0"},
   new[]{"nao","1860","nova_coorte","0","0"}};
  // FIM DOS DADOS
 }
}
