using System;
using System.Diagnostics;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug=UnityEngine.Debug;

// Gerçek Python CLI/UDP + kontrollü Unity fiziği. Sabit saniye ritmi parkurun kalkış
// noktalarını temsil etmez. Donanım, insan tepki süresi veya canlı algılama testi değildir.
public static class ComboSimulatorChecks
{
    private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
    private static JumpPrototype game;
    private static GameAccountClient account;
    private static Process sender;
    private static Rigidbody2D body;
    private static PrototypeCharacter character;
    private static int level,nextTakeoff,applied,packets,firstLevel=1;
    private static double began,sentAt;
    private static float[][] takeoffs;
    private const string Repo=@"C:\Users\Dila\Documents\JumpDetectionTest";
    private static object Get(object target,string name)=>target.GetType().GetField(name,Flags).GetValue(target);
    private static void Set(object target,string name,object value)=>target.GetType().GetField(name,Flags).SetValue(target,value);
    private static void Call(object target,string method)=>target.GetType().GetMethod(method,Flags).Invoke(target,null);
    public static void Run()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Isolated batch project only.");
        EditorSettings.enterPlayModeOptionsEnabled=true;
        EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        new GameObject("Python CLI course checks").AddComponent<JumpPrototype>();
        level=0; firstLevel=1; game=null; began=EditorApplication.timeSinceStartup;
        takeoffs=(float[][])typeof(PrototypeLevelChecks).GetField("Takeoffs",BindingFlags.Static|BindingFlags.NonPublic).GetValue(null);
        EditorApplication.update+=Tick; EditorApplication.isPlaying=true;
    }
    public static void RunLevelFive() { Run(); level=4; firstLevel=5; }
    private static void Tick()
    {
        try
        {
            if(!EditorApplication.isPlaying || Time.frameCount<20) return;
            if(EditorApplication.timeSinceStartup-began>150) throw new Exception("CLI checks timed out.");
            if(game==null)
            {
                game=UnityEngine.Object.FindAnyObjectByType<JumpPrototype>(); if(game==null) return;
                game.enabled=false; Physics2D.simulationMode=SimulationMode2D.Script;
                account=(GameAccountClient)Get(game,"account"); account.StartGuestSession();
                for(int n=1;n<=level;n++) account.SaveRound(n,1000,0,"simulator",true);
                Set(game,"hadSession",true); Set(game,"udpPort",15066);
                UnityEngine.Object.FindAnyObjectByType<PrototypeInterface>().enabled=false;
                body=(Rigidbody2D)Get(game,"player"); character=(PrototypeCharacter)Get(game,"character");
                BeginLevel(); return;
            }
            if(sender!=null)
            {
                if(!sender.HasExited)
                { if(EditorApplication.timeSinceStartup-sentAt>5) throw new Exception("Python sender timed out."); return; }
                string output=sender.StandardOutput.ReadToEnd(),error=sender.StandardError.ReadToEnd();
                if(sender.ExitCode!=0 || !output.Contains("sent_at_unix_ms")) throw new Exception("Python CLI failed: "+error);
                sender.Dispose(); sender=null; packets++;
                Call(game,"ReceiveEvents"); Step(); applied++;
                if(game.JumpCount!=applied) throw new Exception("CLI request was not applied at its grounded takeoff, level "+level);
            }
            for(int step=0;step<120;step++)
            {
                if(!game.IsRunning) { CompleteLevel(); return; }
                if(nextTakeoff<takeoffs[level-1].Length && body.position.x>=takeoffs[level-1][nextTakeoff]
                    && character.IsGrounded && body.linearVelocity.y<=.05f)
                { nextTakeoff++; SendOne(); return; }
                Step();
            }
        }
        catch(Exception error)
        { StopSender(); Debug.LogException(error); EditorApplication.update-=Tick; EditorApplication.Exit(1); }
    }
    private static void Step()
    {
        Call(game,"FixedUpdate"); Physics2D.Simulate(.02f); Call(Get(game,"stage"),"LateUpdate");
    }
    private static void BeginLevel()
    {
        level++; nextTakeoff=applied=packets=0; game.ReturnToLobby();
        if(!game.SelectLevel(level)) throw new Exception("Level selection failed: "+level);
        game.SelectSource(1); game.RetryRun(); Set(game,"runStartsAt",Time.time-1);
        for(int n=0;n<20;n++) Step();
        SendOne(); // İlk olay turun başlatma zıplamasıdır; engel puanı değildir.
    }
    private static void SendOne()
    {
        // CLI beklenirken yalnız testin fizik saati durur; üretim oyununda bekleme eklenmez.
        sender=Process.Start(new ProcessStartInfo {
            FileName=@"C:\Users\Dila\AppData\Local\Programs\Python\Python312\python.exe",
            Arguments="-u -m game_bridge simulate --port 15066 --count 1",
            WorkingDirectory=Repo,UseShellExecute=false,CreateNoWindow=true,
            RedirectStandardOutput=true,RedirectStandardError=true
        });
        sentAt=EditorApplication.timeSinceStartup;
    }
    private static void CompleteLevel()
    {
        var definition=PrototypeLevels.Get(level);
        if(game.ResultText!="Finish reached!") throw new Exception("SIM CLI FAIL level "+level+" x="+body.position.x+" / "+game.ResultText);
        int pads=0; foreach(var h in definition.Hazards) if(h.Type==PrototypeLevels.HazardType.BouncePad) pads++;
        int obstacles=definition.Hazards.Count-pads,bonus=definition.Combos.Count*500;
        for(int n=1;n<=obstacles;n++) bonus+=100*Mathf.Min(n,5);
        if(game.PadBounces!=pads || game.PassedObstacles!=obstacles || game.BonusScore!=bonus || game.Score!=1000+bonus
            || packets!=definition.RequiredJumps+1 || game.JumpCount!=packets)
            throw new Exception("CLI score/Applied/pad count mismatch on level "+level);
        Debug.Log("SIM CLI PASS level "+level+" packets="+packets+" applied="+game.JumpCount+" pads="+pads+" score="+game.Score);
        if(level<5) BeginLevel();
        else { Debug.Log("SIMULATOR CHECKS PASSED / levels "+firstLevel+"..5 / controlled physics, real CLI UDP"); EditorApplication.update-=Tick; EditorApplication.Exit(0); }
    }
    private static void StopSender()
    {
        if(sender==null) return;
        if(!sender.HasExited) sender.Kill();
        sender.Dispose(); sender=null;
    }
}
