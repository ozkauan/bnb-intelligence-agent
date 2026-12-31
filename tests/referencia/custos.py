# Independent reference of the costs, with whole numbers, as the contracts do. It shares no code with the program.
# Units: dollars with 18 decimals, tokens with their own decimals. Every division rounds down, like the EVM.
from fractions import Fraction as F
W=10**18
def isqrt_scale(v,k):  # v*sqrt(k), with 30 digits
    from math import isqrt
    n=F(k)*10**60; return int(F(v)*isqrt(int(n))/10**30)
class Pool:
    def __init__(s,x,y,gx,gy,fee,keep,minfee): s.x,s.y,s.gx,s.gy,s.fee,s.keep,s.min=x,y,gx,gy,fee,keep,minfee
    def at(s,k):
        X,Y=s.x+s.gx,s.y+s.gy; nx=isqrt_scale(X,1/F(k)); ny=isqrt_scale(Y,k); return Pool(nx-s.gx,ny-s.gy,s.gx,s.gy,s.fee,s.keep,s.min)
    def buy(s,inp):
        if s.keep: # V2: the fee is inside the formula and stays in the pool
            net=inp*(10**6-s.fee); out=net*(s.x)//(s.y*10**6+net); s.y+=inp; s.x-=out; return out
        f=max(inp*s.fee//10**6,s.min); net=max(0,inp-f); X,Y=s.x+s.gx,s.y+s.gy; out=X*net//(Y+net); s.y+=net; s.x-=out; return out
    def sell(s,q):
        if s.keep:
            net=q*(10**6-s.fee); out=net*s.y//(s.x*10**6+net); s.x+=q; s.y-=out; return out
        X,Y=s.x+s.gx,s.y+s.gy; gross=min(s.y,Y*q//(X+q)); s.x+=q; s.y-=gross; return max(0,gross-max(gross*s.fee//10**6,s.min))
def usd(v): return int(F(str(v))*W)
def run(size,liq,price=1,dec=18,fee=2500,curve=False,minfee=0,buytax=0,selltax=0,gas=0,approve=0,prot=0,fb=0,fs=0,wallets=1,sales=((1,1),),stays=False,left=1):
    half=F(str(liq))/2; y=int(half*W); x=int(half/F(str(price))*10**dec)
    g=(x//2,y//2) if curve else (0,0); p=Pool(x,y,g[0],g[1],fee,not curve,usd(minfee)); base=Pool(x,y,g[0],g[1],fee,not curve,usd(minfee))
    G,A=usd(gas),usd(approve); held=[];cash=[]
    for w in range(wallets):
        s=usd(size); inp=s-G-s*prot//10000; out=p.buy(inp); held.append(out-out*buytax//10000); cash.append(-s-(fb*G if w==wallets-1 else 0))
    for m in (p,base): m.x=int(m.x*F(str(left))); m.y=int(m.y*F(str(left)))
    first=True
    for i,(k,part) in enumerate(sales):
        m=p if stays else base.at(F(str(k)))
        for w in range(wallets):
            q=int(held[w]*F(str(part))) if i<len(sales)-1 else held[w]; held[w]-=q; arrive=q-q*selltax//10000; out=m.sell(arrive); out-=out*prot//10000
            cash[w]+=out-G-(A if first else 0)-(fs*G if w==wallets-1 else 0)
        first=False
    return [F(c,W) for c in cash]
CASES=[
 ("V2, US$ 5, só a taxa",dict(size=5,liq=50000)),
 ("V2, US$ 5, gas e autorização",dict(size=5,liq=50000,gas=.0046,approve=.00115325)),
 ("V2, US$ 5, pool de US$ 10 mil",dict(size=5,liq=10000,gas=.0046,approve=.00115325)),
 ("V2, US$ 1.000, pool de US$ 10 mil",dict(size=1000,liq=10000,gas=.0046,approve=.00115325)),
 ("imposto de 5% por lado",dict(size=5,liq=50000,buytax=500,selltax=500,gas=.0046,approve=.00115325)),
 ("imposto diferente por lado, ordem grande",dict(size=500,liq=20000,buytax=300,selltax=1000,gas=.0046)),
 ("terminal de 1% por lado",dict(size=5,liq=50000,gas=.0046,approve=.00115325,prot=100)),
 ("uma tentativa perdida por lado",dict(size=5,liq=50000,gas=.1384,approve=.00115325,fb=1,fs=1)),
 ("duas vendas, 1,5 e 0,8",dict(size=100,liq=20000,gas=.0046,approve=.00115325,sales=((1.5,.5),(.8,1)))),
 ("queda de 90%",dict(size=5,liq=10000,gas=.0046,approve=.00115325,sales=((.1,1),))),
 ("token com 9 casas, preço baixo",dict(size=5,liq=50000,price=.0000031,dec=9,gas=.0046)),
 ("token com 2 casas",dict(size=5,liq=50000,price=.013,dec=2,gas=.0046)),
 ("token sem casas, US$ 0,013 cada",dict(size=5,liq=50000,price=.013,dec=0,gas=.0046)),
 ("três carteiras de US$ 100",dict(size=100,liq=50000,gas=.0046,approve=.00115325,wallets=3)),
 ("três carteiras de US$ 100 com imposto de 10%",dict(size=100,liq=10000,buytax=1000,selltax=1000,wallets=3)),
 ("quatro carteiras de US$ 5, terminal e gas alto",dict(size=5,liq=10000,gas=.1384,prot=100,wallets=4)),
 ("três carteiras de US$ 1.000",dict(size=1000,liq=50000,gas=.0046,wallets=3)),
 ("três carteiras de US$ 1.000, taxa de 1%",dict(size=1000,liq=10000,fee=10000,wallets=3)),
 ("curva, US$ 5, taxa mínima",dict(size=5,liq=50000,fee=10000,curve=True,minfee=.4613,gas=.0046,approve=.00115325)),
 ("curva, US$ 25, taxa mínima",dict(size=25,liq=50000,fee=10000,curve=True,minfee=.4613,gas=.0046,approve=.00115325)),
 ("curva, US$ 100, passa da mínima",dict(size=100,liq=50000,fee=10000,curve=True,minfee=.4613,gas=.0046,approve=.00115325)),
 ("curva, três carteiras de US$ 10",dict(size=10,liq=10000,fee=10000,curve=True,minfee=.4613,wallets=3)),
 ("nossa compra fica no pool, imposto de 10%",dict(size=500,liq=10000,fee=0,buytax=1000,selltax=0,stays=True)),
 ("nossa compra e a taxa ficam no pool",dict(size=500,liq=10000,gas=.0046,approve=.00115325,stays=True)),
 ("nossa compra fica no pool, duas vendas com imposto",dict(size=500,liq=10000,fee=10000,buytax=300,selltax=1000,stays=True,sales=((1,.5),(1,1)))),
 ("três carteiras de US$ 1.000, tudo fica no pool",dict(size=1000,liq=50000,gas=.0046,wallets=3,stays=True)),
 ("95% da liquidez retirada, a nossa compra estava no pool",dict(size=250,liq=10000,gas=.0046,approve=.00115325,stays=True,left=.05)),
 ("metade da liquidez retirada, três carteiras no pool",dict(size=100,liq=10000,gas=.0046,wallets=3,stays=True,left=.5)),
]
# Prints the lines of the table in tests/CustosReferencia.cs: python3 custos.py
if __name__=="__main__":
    d=dict(price=1,dec=18,fee=2500,curve=False,minfee=0,buytax=0,selltax=0,gas=0,approve=0,prot=0,fb=0,fs=0,wallets=1,sales=((1,1),),stays=False,left=1)
    for n,c in CASES:
        r=run(**c); a=dict(d,**c); b=lambda v:"true" if v else "false"
        print('   new RefCase("%s",%s,%s,%s,%d,%s,%s,%s,%s,%s,%s,%s,%d,%d,%d,%s,%.12f,%.12f,%s)%s,'%(n,a["size"],a["liq"],"%.7f"%a["price"],a["dec"],a["fee"]/1e4,b(a["curve"]),a["buytax"]/100,a["selltax"]/100,a["gas"],b(a["approve"]),a["prot"]/100,a["fb"],a["fs"],a["wallets"],b(a["stays"]),r[-1],sum(r)/len(r),",".join("%s,%s"%x for x in a["sales"]),"" if a["left"]==1 else "{Left=%s}"%a["left"]))
