using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug=UnityEngine.Debug;

// Gerçek Python CLI ve gerçek zamanlı Unity fiziği. Donanım veya kullanıcı hesabı kullanmaz.
public static class ComboSimulatorChecks
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static JumpPrototype game;
    private static GameAccountClient account;
    private static Process sender;
    private static int level,phase;
    private static double began;
    private static long packets,lastStamp,minInterval,maxInterval;
    private static int lastApplied;
    private static int firstLevel=1;
    private const string Repo=@"C:\Users\Dila\Documents\JumpDetectionTest";
    private static void Set(object target,string field,object value) => target.GetType().GetField(field,Flags).SetValue(target,value);
    private static object Get(object target,string field) => target.GetType().GetField(field,Flags).GetValue(target);
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Use an isolated batchmode project.");
        EditorSettings.enterPlayModeOptionsEnabled=true;
        EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Real one-second simulator integration").AddComponent<JumpPrototype>();
        level=phase=0; began=EditorApplication.timeSinceStartup;
        EditorApplication.update+=Tick; EditorApplication.isPlaying=true;
    }
    public static void RunLevelFive() { Run(); level=4; firstLevel=5; }
    private static void Tick()
    {
        try
        {
            if(!EditorApplication.isPlaying || Time.frameCount<20) return;
            if(game==null)
            {
                Physics2D.simulationMode=SimulationMode2D.FixedUpdate;
                game=UnityEngine.Object.FindAnyObjectByType<JumpPrototype>();
                if(game==null) return;
                account=(GameAccountClient)Get(game,"account");
                account.StartGuestSession();
                for(int previous=1;previous<=level;previous++) account.SaveRound(previous,1000,0,"simulator",true);
                Set(game,"hadSession",true); Set(game,"udpPort",15066);
                var ui=UnityEngine.Object.FindAnyObjectByType<PrototypeInterface>(); ui.enabled=false;
                game.SetWorldVisible(true); BeginLevel();
            }
            if(EditorApplication.timeSinceStartup-began>60) throw new Exception("Simulator timeout on level "+level);
            if(phase==1 && game.Countdown<=0)
            {
                packets=lastStamp=maxInterval=0; minInterval=long.MaxValue; lastApplied=0;
                sender=new Process { StartInfo=new ProcessStartInfo {
                    FileName=@"C:\Users\Dila\AppData\Local\Programs\Python\Python312\python.exe",
                    Arguments="-u -m game_bridge simulate --port 15066 --count 70 --interval 1.0",
                    WorkingDirectory=Repo,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
                }};
                sender.OutputDataReceived+=(_,e)=> {
                    if(e.Data==null) return;
                    var match=Regex.Match(e.Data,"sent_at_unix_ms\"\\s*:\\s*(\\d+)");
                    if(!match.Success) return;
                    long stamp=long.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
                    long previous=Interlocked.Exchange(ref lastStamp,stamp);
                    if(previous>0) { long interval=stamp-previous; minInterval=Math.Min(minInterval,interval); maxInterval=Math.Max(maxInterval,interval); }
                    Interlocked.Increment(ref packets);
                };
                sender.ErrorDataReceived+=(_,e)=>{if(e.Data!=null) Debug.Log("SIM CLI stderr: "+e.Data);};
                sender.Start(); sender.BeginOutputReadLine(); sender.BeginErrorReadLine(); phase=2;
                Debug.Log("SIM CLI START level "+level+" / interval=1.0 / port=15066");
            }
            if(phase==2 && game.JumpCount!=lastApplied)
            {
                lastApplied=game.JumpCount;
                var body=(Rigidbody2D)Get(game,"player");
                Debug.Log("SIM TRACE level "+level+" t="+game.RoundElapsed.ToString("F2",CultureInfo.InvariantCulture)
                    +" x="+body.position.x.ToString("F2",CultureInfo.InvariantCulture)+" applied="+lastApplied+" pads="+game.PadBounces);
            }
            if(phase==2 && !game.IsRunning)
            {
                StopSender();
                var body=(Rigidbody2D)Get(game,"player");
                if(game.ResultText!="Finish reached!") throw new Exception("SIM CLI FAIL level "+level+" x="+body.position.x+" / "+game.ResultText);
                int pads=0; foreach(var h in PrototypeLevels.Get(level).Hazards) if(h.Type==PrototypeLevels.HazardType.BouncePad) pads++;
                if(game.PadBounces!=pads || packets<3)
                    throw new Exception("Simulator count check failed on level "+level+" / pads="+game.PadBounces+" expected="+pads);
                Debug.Log("SIM CLI PASS level "+level+" / packets="+packets+" applied="+game.JumpCount+" pads="+game.PadBounces
                    +" minRecovery="+game.MinimumAppliedRecovery.ToString("F2",CultureInfo.InvariantCulture)
                    +" intervalMs="+minInterval+".."+maxInterval);
                if(level==5) { Debug.Log("SIMULATOR CHECKS PASSED / levels "+firstLevel+"..5"); EditorApplication.update-=Tick; EditorApplication.Exit(0); }
                else BeginLevel();
            }
        }
        catch(Exception error)
        { StopSender(); Debug.LogException(error); EditorApplication.update-=Tick; EditorApplication.Exit(1); }
    }
    private static void BeginLevel()
    {
        level++; game.ReturnToLobby();
        if(!game.SelectLevel(level)) throw new Exception("Level selection failed: "+level);
        game.SelectSource(1); game.RetryRun(); began=EditorApplication.timeSinceStartup; phase=1;
    }
    private static void StopSender()
    {
        if(sender==null) return;
        if(!sender.HasExited) { sender.Kill(); sender.WaitForExit(3000); }
        sender.Dispose(); sender=null;
    }
}
