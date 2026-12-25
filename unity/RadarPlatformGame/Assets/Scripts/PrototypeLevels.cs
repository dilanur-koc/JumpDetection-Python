using System;
using System.Collections.Generic;

// Tek zıplama girdisi için parkur verisi. Ölçüler dünya birimi, SurfaceY ayak hizasıdır.
public static class PrototypeLevels
{
    public enum HazardType { Block, Spikes, LaserFence, PulseGate, Gap, MovingBlock, Drone, SawRoller, BouncePad, CrumbleTile }
    public enum ComboKind { SpikeRun, PadIntro, TrampolineLaunch, LaserCrossing, GateRhythm, CrumbleBridge, FallingSteps, BounceChain, GapCrossing, DroneTunnel, FinalMix }
    public const int CourseVersion = 3;
    // Yalnız parkur yerleşimindeki rahatlık payı; oyuncunun girdisini bekleten bir kilit değildir.
    public const float RecoverySeconds = 1f;
    public sealed class Combo
    {
        public string Name { get; }
        public ComboKind Kind { get; }
        public float StartX { get; }
        public float EndX { get; }
        public int RequiredJumps { get; }
        public IReadOnlyList<Deck> Decks { get; }
        public IReadOnlyList<Hazard> Hazards { get; }
        public Combo(string name,ComboKind kind,float start,float end,int jumps,Deck[] decks,Hazard[] hazards)
        { Name=name; Kind=kind; StartX=start; EndX=end; RequiredJumps=jumps; Decks=Array.AsReadOnly(decks); Hazards=Array.AsReadOnly(hazards); }
    }
    public readonly struct Deck
    {
        public readonly float Left, Right, Top;
        public Deck(float left, float right, float top) { Left = left; Right = right; Top = top; }
    }
    public readonly struct Hazard
    {
        public readonly HazardType Type;
        public readonly float X, SurfaceY, Width, Height, Period, Phase, Range;
        public Hazard(float x, float surfaceY) : this(HazardType.Block, x, surfaceY) { }
        public Hazard(HazardType type, float x, float surfaceY = -2, float width = .8f,
            float height = .8f, float period = 3.6f, float phase = 0, float range = .3f)
        { Type=type; X=x; SurfaceY=surfaceY; Width=width; Height=height; Period=period; Phase=phase; Range=range; }
        public bool CutsRoof => Type == HazardType.Gap || Type == HazardType.CrumbleTile;
    }
    public sealed class Level
    {
        public string Name { get; }
        public string Hint { get; }
        public float SpeedMultiplier { get; }
        public float FinishX { get; }
        public IReadOnlyList<Deck> Decks { get; }
        public IReadOnlyList<Hazard> Hazards { get; }
        public IReadOnlyList<HazardType> Introduced { get; }
        public IReadOnlyList<Combo> Combos { get; }
        // Başlatma hareketi ve otomatik pedler bu sayıya dahil değildir.
        public int RequiredJumps { get; }
        public float RecoveryDistance(float baseSpeed) => baseSpeed*SpeedMultiplier*RecoverySeconds;
        public Level(string name, string hint, float speed, float finish, Combo[] combos, params HazardType[] introduced)
        {
            Name=name; Hint=hint; SpeedMultiplier=speed; FinishX=finish;
            var decks=new List<Deck>(); var hazards=new List<Hazard>();
            foreach(var combo in combos) { decks.AddRange(combo.Decks); hazards.AddRange(combo.Hazards); RequiredJumps+=combo.RequiredJumps; }
            Decks=decks.AsReadOnly(); Hazards=hazards.AsReadOnly(); Combos=Array.AsReadOnly(combos); Introduced=Array.AsReadOnly(introduced);
        }
    }
    private static Hazard Spike(float x, float y=-2) => new Hazard(HazardType.Spikes,x,y,1.15f,.3f);
    private static Hazard Laser(float x, float y=-2) => new Hazard(HazardType.LaserFence,x,y,1,.48f);
    private static Hazard Gate(float x, float y=-2, float phase=0) => new Hazard(HazardType.PulseGate,x,y,.85f,.9f,8,phase);
    private static Hazard Saw(float x, float y=-2) => new Hazard(HazardType.SawRoller,x,y,.8f,.8f);
    private static Hazard Moving(float x, float y=-2) => new Hazard(HazardType.MovingBlock,x,y,.8f,.8f,4,0,.3f);
    private static Hazard Pit(float x,float width=1.8f) => new Hazard(HazardType.Gap,x,-2,width,0);
    private static Hazard Tile(float x,float width=1.6f,float y=-2) => new Hazard(HazardType.CrumbleTile,x,y,width,.28f,(width+.8f)/3f+.2f);
    private static Hazard Pad(float x, float y=-2,float width=1) => new Hazard(HazardType.BouncePad,x,y,width,.08f);
    private static Combo Segment(string name,ComboKind kind,float start,float end,int jumps,Hazard[] hazards,params Deck[] decks) => new Combo(name,kind,start,end,jumps,decks,hazards);
    private static Combo ExitRoof(Combo original,float start,HazardType exitHazard=HazardType.Spikes)
    {
        // Finalde çıkış zıplaması, bölüme özgü engel ve otomatik alçalan ikinci platform.
        // Çatı altındaki gerçek boşluk, platformun altından yürüyerek atlanmasını önler.
        Hazard obstacle=exitHazard switch {
            HazardType.LaserFence=>Laser(start+6.5f,-1.2f),
            HazardType.SawRoller=>Saw(start+6.5f,-1.2f),
            HazardType.MovingBlock=>Moving(start+6.5f,-1.2f),
            _=>Spike(start+6.5f,-1.2f)
        };
        var hazards=new List<Hazard>(original.Hazards) { Pit(start+4,8),obstacle };
        var decks=new List<Deck>(original.Decks) { new Deck(start,start+8,-1.2f),new Deck(start+8,start+14,-1.6f) };
        return Segment(original.Name,original.Kind,original.StartX,start+16,original.RequiredJumps+2,hazards.ToArray(),decks.ToArray());
    }
    private static readonly Level[] All = {
        // İlk grupta ritmi öğren; tek pedle kısa çatıya çık, son iki dikende tekrar uygula.
        new Level("FIRST CONTACT","Clear the spikes, ride the pad, then climb the exit roofs.",1.03f,74,new[]{
            Segment("SPIKE RUN",ComboKind.SpikeRun,0,18,2,new[]{Spike(5),Spike(13.5f)}),
            Segment("FIRST ROOF",ComboKind.TrampolineLaunch,20,36,1,new[]{Pad(22),Spike(29.8f,-.8f)},new Deck(23.6f,35,-.8f)),
            ExitRoof(Segment("HOME STRETCH",ComboKind.SpikeRun,38,54,2,new[]{Spike(42),Spike(50)}),56)
        },HazardType.Spikes,HazardType.BouncePad,HazardType.Gap),
        new Level("NEON STEPS","Ride the roofs, cross the lasers and descend the final ledges.",1.08f,88,new[]{
            Segment("TRAMPOLINE LAUNCH",ComboKind.TrampolineLaunch,0,23,2,new[]{Pad(3),Spike(10.8f,-.8f),Spike(18.8f,-.8f)},new Deck(4.6f,22,-.8f)),
            Segment("LASER CROSSING",ComboKind.LaserCrossing,25,44,2,new[]{Laser(28),Laser(36.5f)}),
            // Çatının altında açık boşluk var; platformun altından yürüyerek geçilemez.
            ExitRoof(Segment("ROOF RETURN",ComboKind.FallingSteps,45,64,2,new[]{Pit(55,14),new Hazard(56.8f,-1.2f)},new Deck(48,62,-1.2f)),70,HazardType.LaserFence)
        },HazardType.LaserFence),
        // Kapı evreleri tur saatine bağlıdır; yeniden denemede aynı geçiş penceresi gelir.
        new Level("DOUBLE PULSE","Cross the gates and bridge, then take the stepped exit roofs.",1.13f,88,new[]{
            Segment("GATE RHYTHM",ComboKind.GateRhythm,-4,24,2,new[]{Gate(.7f),Saw(8.8f),Spike(17.2f)}),
            Segment("CRUMBLE BRIDGE",ComboKind.CrumbleBridge,26,43,2,new[]{Spike(29),Tile(34.6f),Tile(36.2f),Tile(37.8f),Pit(39.4f,1.6f)}),
            ExitRoof(Segment("PULSE RETURN",ComboKind.GateRhythm,45,66,2,new[]{Gate(47,-2,3),Saw(54),Moving(62)}),70,HazardType.SawRoller)
        },HazardType.PulseGate,HazardType.SawRoller,HazardType.CrumbleTile),
        new Level("SKYLINE HOP","Ride both pads, cross the broken skyline and climb the final roofs.",1.18f,102,new[]{
            Segment("FALLING STEPS",ComboKind.FallingSteps,-2,30.5f,3,new[]{Pit(6,8),Tile(11.5f,3,-1),Spike(19.2f,-1.4f),Spike(29.2f)},new Deck(2,10,-.5f),new Deck(13,23,-1.4f)),
            Segment("BOUNCE CHAIN",ComboKind.BounceChain,31.5f,50.5f,1,new[]{Pad(34),Pit(35.2f,2.4f),Pad(38,-2,1.8f),Pit(39.45f,1.9f),Spike(48.5f)}),
            ExitRoof(Segment("BROKEN SKYLINE",ComboKind.GapCrossing,52,79,3,new[]{Pit(57),Spike(65),Pit(73)}),84)
        },HazardType.Gap,HazardType.CrumbleTile,HazardType.BouncePad),
        new Level("OVERDRIVE","Cross the drone tunnel and bridge, then conquer the rooftop finale.",1.23f,120,new[]{
            Segment("DRONE TUNNEL",ComboKind.DroneTunnel,-5,20,3,new[]{new Hazard(HazardType.Drone,-2.5f,-2,.6f,.55f,3,0,.2f),Spike(2.2f),Spike(10.2f),Saw(18.2f)}),
            Segment("LONG CRUMBLE BRIDGE",ComboKind.CrumbleBridge,22,48,3,new[]{Laser(26),Tile(31.6f),Tile(33.2f),Tile(34.8f),Tile(36.4f),Pit(38.1f,1.8f),Moving(45.2f)}),
            ExitRoof(Segment("FINAL MIX",ComboKind.FinalMix,50,96,3,new[]{Pad(53),Laser(64.7f,-.8f),Gate(78,-2,5),Moving(85.3f),Spike(93.3f)},new Deck(54.6f,74,-.8f)),102,HazardType.MovingBlock)
        },HazardType.Drone)
    };
    public static int Count => All.Length;
    public static Level Get(int number)
    {
        if(number<1 || number>Count) throw new ArgumentOutOfRangeException(nameof(number));
        return All[number-1];
    }
}
