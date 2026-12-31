using System;
using System.Collections.Generic;
using System.Linq;

// Inserted video consumes song time in both modes. Keep both mappings so a
// toggle preserves position even for a segment starting inside an insert.
sealed class MusicTiming {
 readonly EditClock inserts;
 public readonly EditClock Cuts;
 public readonly List<int[]> Gaps=new List<int[]>();
 public MusicTiming(List<int[]> skips,IEnumerable<Addition> extras){
  var main=new EditClock(skips);
  var inserted=new List<int[]>();int shift=0;
  foreach(var group in extras.Where(a=>!a.Music).GroupBy(a=>main.Source(main.Display(a.At),false)).OrderBy(g=>g.Key)){
   int begin=group.Key+shift;
   shift+=group.Sum(a=>a.Length);
   inserted.Add(new[]{begin,group.Key+shift});
  }
  inserts=new EditClock(inserted);
  foreach(var gap in skips)Gaps.Add(new[]{inserts.Source(gap[0]),inserts.Source(gap[1],false)});
  Cuts=new EditClock(Gaps);
 }
 public int Position(int source,bool continuous){
  int raw=inserts.Source(source,false);
  return continuous?Cuts.Display(raw):raw;
 }
 public int Source(int position,bool continuous,bool right=true){
  return inserts.Display(continuous?Cuts.Source(position,right):position);
 }
 public int Convert(int position,bool before,bool after){
  return before==after?position:after?Cuts.Display(position):Cuts.Source(position);
 }
}

partial class Studio {
 MusicTiming musicMap;
 bool Continuous(Addition item){return item!=null&&item.Continuous.HasValue?item.Continuous.Value:engine.ConformMusic;}
 int SongTime(Addition item,int source){return musicMap.Position(source,Continuous(item));}
 int ConvertSong(int value,Addition from,Addition to){return musicMap.Convert(value,Continuous(from),Continuous(to));}
 int NextSongTime(int row){
  return engine.Extras.Where(x=>x.Music&&x.MusicRow==row).Select(x=>ConvertSong(x.At+x.Length,x,null)).DefaultIfEmpty(0).Max();
 }
 void RefreshConform(){
  if(conformButton==null)return;
  bool song=deleteExtra!=null&&deleteExtra.Music&&engine!=null&&engine.Extras.Contains(deleteExtra);
  conformButton.Enabled=!ManualVideo&&!busy&&movie!=null&&(song||picked!=null&&picked.Item.Visual);
  conformButton.Text=(song?Continuous(deleteExtra):picked!=null&&picked.Conformed)?"Unconform":"Conform";
 }
 void ToggleSong(Addition song){
  if(busy||ManualVideo||song==null||!song.Music||!engine.Extras.Contains(song))return;
  bool old=Continuous(song);
  Stop();Remember(old?"Unconform music":"Conform music");
  song.At=musicMap.Convert(song.At,old,!old);
  song.Continuous=!old;deleteExtra=song;RefreshConform();songs.Invalidate();
  status.Text=old?"Music follows Main skips.":"Music plays continuously across Main cuts.";
 }
}
