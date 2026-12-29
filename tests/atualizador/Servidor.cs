// Servidor HTTPS local que ocupa o lugar de raw.githubusercontent.com nos testes do atualizador. So roda na maquina descartavel do GitHub.
using System;using System.Collections.Generic;using System.IO;using System.Net;using System.Net.Security;using System.Net.Sockets;using System.Security.Authentication;using System.Security.Cryptography.X509Certificates;using System.Text;using System.Threading;
public sealed class Falha {public int Status=200,CortarEm=-1,Parar,Taxa;public bool SemTamanho;public long TamanhoDito=-1;public string Destino;} // Parar = ms sem responder, no meio do corpo. Taxa = bytes por segundo
public sealed class ServidorFalso:IDisposable {
 readonly TcpListener porta;readonly X509Certificate2 cert;volatile bool fim;
 public string Raiz;public readonly Dictionary<string,Falha> Falhas=new Dictionary<string,Falha>();public readonly List<string> Pedidos=new List<string>();public long Bytes;
 public ServidorFalso(X509Certificate2 c,string raiz){cert=c;Raiz=raiz;porta=new TcpListener(IPAddress.Loopback,443);porta.Start();var t=new Thread(Aceitar){IsBackground=true};t.Start();}
 public string[] Vistos(){lock(Pedidos)return Pedidos.ToArray();}
 public void Zerar(){lock(Pedidos){Pedidos.Clear();Falhas.Clear();Bytes=0;}}
 public void Falhar(string caminho,Falha f){lock(Pedidos)Falhas[caminho]=f;}
 void Aceitar(){while(!fim)try{var c=porta.AcceptTcpClient();var t=new Thread(()=>Atender(c)){IsBackground=true};t.Start();}catch(Exception){if(fim)return;}}
 void Atender(TcpClient c){
  using(c)try{using(var s=new SslStream(c.GetStream(),false)){
   s.AuthenticateAsServer(cert,false,SslProtocols.Tls12,false);var r=new StreamReader(s,Encoding.ASCII);string linha=r.ReadLine();if(linha==null)return;string x;while(!string.IsNullOrEmpty(x=r.ReadLine())){}
   string caminho=linha.Split(' ')[1],curto=caminho.Replace("/teste/canal/updates/","");Falha f;lock(Pedidos){Pedidos.Add(curto);if(!Falhas.TryGetValue(curto,out f))f=new Falha();}
   string arquivo=Path.Combine(Raiz,curto.Replace('/','\\'));int status=f.Status!=200?f.Status:File.Exists(arquivo)?200:404;byte[] corpo=status==200?File.ReadAllBytes(arquivo):new byte[0];
   string topo="HTTP/1.1 "+status+" X\r\nConnection: close\r\n"+(f.Destino==null?"":"Location: "+f.Destino+"\r\n")+(f.SemTamanho?"":"Content-Length: "+(f.TamanhoDito>=0?f.TamanhoDito:corpo.Length)+"\r\n")+"\r\n";var b=Encoding.ASCII.GetBytes(topo);s.Write(b,0,b.Length);
   int ate=f.CortarEm>=0?Math.Min(f.CortarEm,corpo.Length):corpo.Length,bloco=f.Taxa>0?Math.Max(1024,f.Taxa/20):65536;if(f.Parar>0)bloco=Math.Max(1,ate/2);
   for(int i=0;i<ate;i+=bloco){int n=Math.Min(bloco,ate-i);if(f.Parar>0&&i>=ate/2){Thread.Sleep(f.Parar);f.Parar=0;}s.Write(corpo,i,n);lock(Pedidos)Bytes+=n;if(f.Taxa>0)Thread.Sleep(50);}
   s.Flush();
  }}catch(Exception){}
 }
 public void Dispose(){fim=true;porta.Stop();}
}
