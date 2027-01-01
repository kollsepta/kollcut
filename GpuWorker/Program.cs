using Whisper.net;
using Whisper.net.LibraryLoader;
using System;
using System.IO;
using System.Text.Json;
using System.Collections.Generic;
RuntimeOptions.ForcedRuntimeLibrary=RuntimeLibrary.Vulkan;
using var factory=WhisperFactory.FromPath(args[0],new WhisperFactoryOptions{UseGpu=true});
using var pcm=File.OpenRead(args[1]);
while(Console.ReadLine() is string line){
 var bounds=line.Split(' ');int start=int.Parse(bounds[0]), length=int.Parse(bounds[1]);
 var bytes=new byte[length*32];pcm.Position=start*32L;pcm.ReadExactly(bytes);
 var samples=new float[length*16];for(int i=0;i<samples.Length;i++)samples[i]=BitConverter.ToInt16(bytes,i*2)/32768f;
 using var processor=factory.CreateBuilder().WithLanguage(args.Length>2?args[2]:"en").WithThreads(6).WithNoContext().WithTokenTimestamps().WithMaxSegmentLength(1).SplitOnWord().WithBeamSearchSamplingStrategy(b=>b.WithBeamSize(3)).WithProgressHandler(p=>Console.WriteLine("progress "+p)).Build();
 var data=new List<object>();
 await foreach(var word in processor.ProcessAsync(samples))data.Add(new{text=word.Text,offsets=new{from=(int)word.Start.TotalMilliseconds,to=(int)word.End.TotalMilliseconds}});
 Console.WriteLine(JsonSerializer.Serialize(new{transcription=data}));
}
