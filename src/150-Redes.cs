using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace BNBIntelligence {
 // The blockchains that the program can name. The identity of a market is network + asset + market, and only this file says how an address of each network is written.
 // Evm = 20 bytes in hexadecimal, where upper and lower case are the same address. Solana = 32 bytes in base58, where changing one letter to upper case is another address.
 public enum AddressForm {Evm,Solana}
 public sealed class ChainInfo {
  public string Id,Gecko,Name,Coin,Wrapped; // Id = the name of DEX Screener, also used in every file. Gecko = the name of GeckoTerminal. Wrapped = the contract of its own coin
  public string Proof;                      // what a node of this network must answer: the number of the chain, or the hash of the first block
  public AddressForm Form;public bool Observed; // Observed = there is an adapter in the multichain study. The engine knows only BNB Chain
 }
 public static class Chains {
  public const string Bsc="bsc",Ethereum="ethereum",Solana="solana";
  public static readonly ChainInfo[] All={
   new ChainInfo{Id=Bsc,Gecko="bsc",Name="BNB Chain",Coin="BNB",Wrapped="0xbb4cdb9cbd36b01bd1cbaebf2de08d9173bc095c",Proof="0x38",Form=AddressForm.Evm,Observed=true},
   new ChainInfo{Id=Ethereum,Gecko="eth",Name="Ethereum",Coin="ETH",Wrapped="0xc02aaa39b223fe8d0a0e5c4f27ead9083c756cc2",Proof="0x1",Form=AddressForm.Evm,Observed=true},
   new ChainInfo{Id=Solana,Gecko="solana",Name="Solana",Coin="SOL",Wrapped="So11111111111111111111111111111111111111112",Proof="5eykt4UsFv8P8NJdTREpY1vzqKqZKvdpKuc147dw2N9d",Form=AddressForm.Solana,Observed=true},
   new ChainInfo{Id="base",Gecko="base",Name="Base",Coin="ETH",Wrapped="0x4200000000000000000000000000000000000006",Proof="0x2105",Form=AddressForm.Evm}};
  public static ChainInfo Find(string id){return All.FirstOrDefault(c=>c.Id==id);}
  // Null = this is not an address of that network. An address is never repaired or guessed.
  public static string Address(string chain,string text){
   var c=Find(chain);if(c==null||text==null)return null;if(c.Form==AddressForm.Evm)return PublicApi.IsAddress(text)?text.ToLowerInvariant():null;
   var b=Base58(text);return b!=null&&b.Length==32?text:null;
  }
  // The market is a contract or an account, except in Uniswap V4, where every pool lives inside one contract and has a number of 32 bytes.
  public static string Market(string chain,string text){var c=Find(chain);return c==null||text==null?null:c.Form==AddressForm.Evm&&Regex.IsMatch(text,"^0x[0-9a-fA-F]{64}$")?text.ToLowerInvariant():Address(chain,text);}
  const string Letters="123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
  public static string ToBase58(byte[] data){
   var digits=new List<int>();foreach(byte b in data){int carry=b;for(int i=0;i<digits.Count;i++){carry+=digits[i]<<8;digits[i]=carry%58;carry/=58;}while(carry>0){digits.Add(carry%58);carry/=58;}}
   digits.Reverse();return new string('1',data.TakeWhile(b=>b==0).Count())+string.Concat(digits.Select(d=>Letters[d]));
  }
  public static byte[] Base58(string text,int most=90){
   if(string.IsNullOrEmpty(text)||text.Length>most)return null;var bytes=new List<byte>();
   foreach(char ch in text){int carry=Letters.IndexOf(ch);if(carry<0)return null;for(int i=0;i<bytes.Count;i++){carry+=bytes[i]*58;bytes[i]=(byte)carry;carry>>=8;}while(carry>0){bytes.Add((byte)carry);carry>>=8;}}
   for(int i=0;i<text.Length&&text[i]=='1';i++)bytes.Add(0);bytes.Reverse();return bytes.ToArray();
  }
 }
}
