using HotfixStudio.Core;
using System.Net;
using System.Buffers.Binary;
using System.Text;
if (args.Contains("--real"))
{
    int inputIndex = Array.IndexOf(args, "--real") + 1;
    if (inputIndex >= args.Length || args[inputIndex].StartsWith("--"))
        throw new ArgumentException("Usage: --real <hotfix.json>");
    using var json = System.Text.Json.JsonDocument.Parse(await File.ReadAllTextAsync(args[inputIndex]));
    var obj=json.RootElement;var real=new DownloadService(Console.WriteLine);
    string verification=Path.GetFullPath(Path.Combine("artifacts","download-verification"));
    var realPlan=await real.BuildPlanAsync(new(obj.GetProperty("assetBundleUrl").GetString()!,obj.GetProperty("exResourceUrl").GetString()!,obj.GetProperty("luaUrl").GetString()!,"Windows",Path.Combine(verification,"sample-download"),true,true,true),default);
    Directory.CreateDirectory(verification);await File.WriteAllTextAsync(Path.Combine(verification,"download-plan.json"),System.Text.Json.JsonSerializer.Serialize(realPlan));
    Console.WriteLine("REAL PLAN " + realPlan.Items.Count + " " + string.Join(", ",realPlan.Items.GroupBy(i=>i.RelativePath.Split('/')[0]).Select(g=>g.Key+"="+g.Count())));
    var small=realPlan.Items.FirstOrDefault(i=>i.Size is >0 and <1048576 && !Path.GetFileName(i.RelativePath).StartsWith("M_") && !Path.GetFileName(i.RelativePath).StartsWith("BlockV_") && !Path.GetFileName(i.RelativePath).StartsWith("DesignV_") && !Path.GetFileName(i.RelativePath).StartsWith("LuaV_")) ?? realPlan.Items.First(i=>i.Size is >0 and <1048576);
    await real.DownloadAsync(new([small],realPlan.OutputDirectory),1,new InlineProgress(p=>Console.WriteLine("REAL "+p.Completed+"/"+p.Total+" "+p.BytesTransferred)),default);Console.WriteLine("REAL SAMPLE " + small);return;
}
var fixtures = new Dictionary<string, byte[]>();
const string root = "https://fixture.test/";
byte[] words = Enumerable.Range(0,16).Select(i=>(byte)i).ToArray();
string swapped = "03020100070605040b0a09080f0e0d0c";
string straight = Convert.ToHexString(words).ToLowerInvariant();
byte[] Header() { var b=new byte[44];words.CopyTo(b,28);return b; }
byte[] Index(bool design) { using var m=new MemoryStream();using var w=new BinaryWriter(m);w.Write(new byte[8]); BE(w,1);BE(w,1);BE(w,42);w.Write(words); var size=new byte[8];BinaryPrimitives.WriteInt64BigEndian(size,3);w.Write(size);BE(w,1);BE(w,12);BE(w,3);BE(w,0);w.Write(design ? new byte[]{0,2,(byte)'e',(byte)'n'} : new byte[]{0});return m.ToArray(); }
void BE(BinaryWriter w,int v) { var b=new byte[4];BinaryPrimitives.WriteInt32BigEndian(b,v);w.Write(b); }
foreach(var prefix in new[]{"Lua","Design"}) { string category=prefix=="Lua"?"lua":"design";fixtures[root+category+"/client/Windows/M_"+prefix+"V.bytes"]=Header();fixtures[root+category+"/client/Windows/"+prefix+"V_"+swapped+".bytes"]=Index(prefix=="Design"); }
fixtures[root+"asb/client/Windows/Archive/M_ArchiveV.bytes"]=Encoding.UTF8.GetBytes("{\"FileName\":\"M_BlockV\",\"ContentHash\":\""+straight+"\",\"BaseAssetsDownloadUrl\":\"base\"}\n");
using(var m=new MemoryStream()) { using var w=new BinaryWriter(m);w.Write(new byte[20]);w.Write(1);w.Write(0);w.Write(words);w.Write(new byte[4]);w.Write(3);fixtures[root+"asb/client/Windows/Block/BlockV_"+straight+".bytes"]=m.ToArray(); }
fixtures[root+"base/client/Windows/Block/"+swapped+".block"]=[1,2,3];
fixtures[root+"lua/client/Windows/"+straight+".bytes"]=[1,2,3];
fixtures[root+"design/client/Windows/en/"+straight+".bytes"]=[1,2,3];
var handler=new FixtureHandler(fixtures);var svc=new DownloadService(Console.WriteLine,new HttpClient(handler));
string output=Path.Combine(Path.GetTempPath(),"hotfix-tests-"+Guid.NewGuid().ToString("N"));
try {
var plan=await svc.BuildPlanAsync(new(root+"asb",root+"design",root+"lua","Windows",output,true,true,true),default);
Assert(plan.Items.Count==9,"all manifests, indexes and payloads");Assert(plan.Items.Any(i=>i.Url.Contains("/base/")),"ASB base URL");Assert(plan.Items.Any(i=>i.Url.Contains("/en/")),"Design language");
handler.FailOnce=plan.Items.Last().Url;await svc.DownloadAsync(plan,3,new Progress<DownloadProgress>(),default);Assert(handler.FailCount==2,"retry");Assert(plan.Items.All(i=>File.Exists(Path.Combine(output,i.RelativePath))),"download output");Assert(!Directory.GetFiles(output,"*.part",SearchOption.AllDirectories).Any(),"no part after success");
var wrong=new DownloadPlan([new(root+"lua/client/Windows/"+straight+".bytes","wrong.bytes",4)],output);await Throws(()=>svc.DownloadAsync(wrong,1,new Progress<DownloadProgress>(),default));Assert(!File.Exists(Path.Combine(output,"wrong.bytes")),"size mismatch never publishes");
int requests=handler.RequestCount;await svc.DownloadAsync(plan,3,new Progress<DownloadProgress>(),default);Assert(handler.RequestCount==requests,"completed stamps skip requests");
await File.WriteAllBytesAsync(Path.Combine(output,plan.Items.Last().RelativePath),new byte[4]);await svc.DownloadAsync(plan,3,new Progress<DownloadProgress>(),default);Assert(handler.RequestCount==requests+1,"modified file redownloads");
var unsafePlan=new DownloadPlan([new(root+"lua/client/Windows/"+straight+".bytes","../escape.bytes")],output);await Throws(()=>svc.DownloadAsync(unsafePlan,1,new Progress<DownloadProgress>(),default));
using var cancelled=new CancellationTokenSource();cancelled.Cancel();await Throws(()=>svc.DownloadAsync(plan,1,new Progress<DownloadProgress>(),cancelled.Token));
using var midCancel=new CancellationTokenSource();int completedAfterCancel=0;
var midProgress=new InlineProgress(p=>{completedAfterCancel=p.Completed;if(p.BytesTransferred>0)midCancel.Cancel();});
await Throws(()=>svc.DownloadAsync(new DownloadPlan([new(root+"lua/client/Windows/"+straight+".bytes","cancel.bytes",3)],output),1,midProgress,midCancel.Token));
Assert(completedAfterCancel==0 && !File.Exists(Path.Combine(output,"cancel.bytes")),"midstream cancellation never publishes");Assert(!Directory.GetFiles(output,"*.part",SearchOption.AllDirectories).Any(),"cancel cleans parts");
// Adopt external ASB files without an application ledger, but reject incomplete and stale files.
string resumeRoot=Path.Combine(output,"resume"); Directory.CreateDirectory(Path.Combine(resumeRoot,"Asb"));
var resumeItems=new List<DownloadItem>();
for(int i=0;i<6;i++) {
    string name=new string((char)('a'+i),32)+".block";
    string url=root+"resume/"+name; fixtures[url]=[1,2,3];
    resumeItems.Add(new(url,"Asb/"+name,i==5?null:3));
}
string indexName="Asb/M_ArchiveV.bytes";fixtures[root+"resume/index"]=[1,2,3];
resumeItems.Add(new(root+"resume/index",indexName,3,Convert.ToHexString(System.Security.Cryptography.MD5.HashData(new byte[]{1,2,3}))));
await File.WriteAllBytesAsync(Path.Combine(resumeRoot,resumeItems[0].RelativePath),new byte[]{1,2,3});
var originalTime=File.GetLastWriteTimeUtc(Path.Combine(resumeRoot,resumeItems[0].RelativePath));
await File.WriteAllBytesAsync(Path.Combine(resumeRoot,resumeItems[1].RelativePath),new byte[]{1,2});
await File.WriteAllBytesAsync(Path.Combine(resumeRoot,resumeItems[2].RelativePath),new byte[]{1,2,3,4});
await File.WriteAllBytesAsync(Path.Combine(resumeRoot,resumeItems[4].RelativePath),new byte[]{0,0,0});
await File.WriteAllTextAsync(Path.Combine(resumeRoot,resumeItems[4].RelativePath)+".aria2","unfinished");
await File.WriteAllBytesAsync(Path.Combine(resumeRoot,resumeItems[5].RelativePath),new byte[]{1,2,3});
await File.WriteAllBytesAsync(Path.Combine(resumeRoot,indexName),new byte[]{9,9,9});
requests=handler.RequestCount;
var resumePlan=new DownloadPlan(resumeItems,resumeRoot); DownloadProgress? finalProgress=null;
var resumed=await svc.DownloadAsync(resumePlan,4,new InlineProgress(p=>finalProgress=p),default);
Assert(resumed.Completed==7 && resumed.Skipped==1 && resumed.BytesTransferred==18,"external file skip and accurate totals");
Assert(handler.RequestCount==requests+6,"only missing, wrong-size, aria2, unknown-size, stale-index requested");
Assert(File.GetLastWriteTimeUtc(Path.Combine(resumeRoot,resumeItems[0].RelativePath))==originalTime,"existing complete block untouched");
Assert(resumeItems.All(i=>File.ReadAllBytes(Path.Combine(resumeRoot,i.RelativePath)).SequenceEqual(new byte[]{1,2,3})),"all files complete after resume");
Assert(finalProgress!.Skipped==1 && finalProgress.Completed==7,"skip count reported");
requests=handler.RequestCount;
var again=await svc.DownloadAsync(resumePlan,4,new InlineProgress(_=>{}),default);
Assert(handler.RequestCount==requests && again.Skipped==7 && again.BytesTransferred==0,"repeat run performs no payload requests");
var forced=await svc.DownloadAsync(resumePlan,4,new InlineProgress(_=>{}),default,skipExistingAsb:false);
Assert(handler.RequestCount==requests+7 && forced.Skipped==0,"uncheck redownloads all ASB including recorded files");
fixtures[root+"lua/client/Windows/LuaV_"+swapped+".bytes"]=[1,2];await Throws(()=>svc.BuildPlanAsync(new("","",root+"lua","Windows",output,false,false,true),default));
Console.WriteLine("PASS: external ASB resume, incomplete files, aria2 marker, stale same-size index, unknown length, counters, repeat skip and force redownload");
Console.WriteLine("PASS: plan, endian/hash, base URL, language, retry, output, size failure, path traversal, cancellation, malformed manifest");
} finally { if(Directory.Exists(output))Directory.Delete(output,true); }
void Assert(bool ok,string name) { if(!ok)throw new Exception(name); }
async Task Throws(Func<Task> task) { try { await task(); } catch { return; } throw new Exception("Expected failure"); }
sealed class FixtureHandler(Dictionary<string,byte[]> files):HttpMessageHandler {
public string? FailOnce;public int FailCount;public int RequestCount;
protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token) { token.ThrowIfCancellationRequested();Interlocked.Increment(ref RequestCount);string url=request.RequestUri!.AbsoluteUri;if(url==FailOnce&&Interlocked.Increment(ref FailCount)==1)return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));return Task.FromResult(new HttpResponseMessage(files.ContainsKey(url)?HttpStatusCode.OK:HttpStatusCode.NotFound){Content=new ByteArrayContent(files.GetValueOrDefault(url)??[])}); }
}
sealed class InlineProgress(Action<DownloadProgress> report):IProgress<DownloadProgress> { public void Report(DownloadProgress value)=>report(value); }
