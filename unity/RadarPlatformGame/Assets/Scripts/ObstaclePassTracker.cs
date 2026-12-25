using System;
using System.Collections.Generic;
using UnityEngine;

// Tek geçiş kaynağı. Fizik/girdi üretmez; aynı engel Retry'a kadar ikinci kez ödüllendirilmez.
public sealed class ObstaclePassTracker
{
    public readonly struct Notice
    {
        public readonly int HazardIndex, Points, Multiplier;
        public readonly bool Combo;
        public readonly Vector2 Position;
        public Notice(int index, int points, int multiplier, bool combo, Vector2 position)
        { HazardIndex=index; Points=points; Multiplier=multiplier; Combo=combo; Position=position; }
    }
    private readonly IReadOnlyList<NeonHazard> hazards;
    private readonly bool[] passed, comboPassed;
    private readonly int[] comboForHazard, remaining;
    public int Bonus { get; private set; }
    public int Multiplier { get; private set; }
    public int PassedCount { get; private set; }
    public int ComboCount { get; private set; }
    public bool HasPassed(int index) => passed[index];

    public ObstaclePassTracker(IReadOnlyList<NeonHazard> items, IReadOnlyList<PrototypeLevels.Combo> combos)
    {
        hazards=items; passed=new bool[items.Count]; comboForHazard=new int[items.Count];
        remaining=new int[combos.Count]; comboPassed=new bool[combos.Count];
        int index=0;
        for(int c=0;c<combos.Count;c++)
            foreach(var definition in combos[c].Hazards)
            {
                comboForHazard[index++]=c;
                if(definition.Type!=PrototypeLevels.HazardType.BouncePad) remaining[c]++;
            }
    }
    public void Reset()
    {
        Bonus=Multiplier=PassedCount=ComboCount=0;
        Array.Clear(passed,0,passed.Length); Array.Clear(comboPassed,0,comboPassed.Length);
        Array.Clear(remaining,0,remaining.Length);
        for(int i=0;i<hazards.Count;i++)
            if(hazards[i].Definition.Type!=PrototypeLevels.HazardType.BouncePad) remaining[comboForHazard[i]]++;
    }
    // Kaybedilen seri bonus toplamını silmez; yeni deneme bütün puanı sıfırlar.
    public int LoseStreak() { int previous=Multiplier; Multiplier=0; return previous; }

    public void Observe(Bounds player, bool safelyGrounded, Action<Notice> notify)
    {
        for(int i=0;i<hazards.Count;i++)
        {
            var h=hazards[i]; var d=h.Definition;
            if(passed[i] || d.Type==PrototypeLevels.HazardType.BouncePad) continue;
            // Kare bütünüyle sağ kenarı geçmelidir. Görsel titreme değil, engelin fizik kökü kullanılır.
            float right=h.transform.position.x+d.Width/2;
            if(player.min.x<=right+.01f) continue;
            if(d.CutsRoof && (!safelyGrounded || !SafeLanding(player))) continue;
            passed[i]=true; PassedCount++; Multiplier=Math.Min(5,Multiplier+1);
            int points=100*Multiplier; Bonus+=points;
            notify(new Notice(i,points,Multiplier,false,new Vector2(h.transform.position.x,d.SurfaceY+Mathf.Max(.15f,d.Height))));
            int c=comboForHazard[i]; remaining[c]--;
            if(remaining[c]==0 && !comboPassed[c])
            {
                comboPassed[c]=true; ComboCount++; Bonus+=500;
                notify(new Notice(i,500,Multiplier,true,player.center));
            }
        }
    }
    private bool SafeLanding(Bounds player)
    {
        // Bir sonraki çöken parçaya basmak köprünün güvenli tarafına inmek değildir.
        // Daha yüksekteki kalıcı platform ise alttaki çukurdan bağımsız güvenli yüzeydir.
        foreach(var h in hazards)
        {
            var d=h.Definition;
            if(!d.CutsRoof || player.min.y>d.SurfaceY+.2f) continue;
            float left=d.X-d.Width/2, right=d.X+d.Width/2;
            if(player.max.x>left+.01f && player.min.x<right-.01f) return false;
        }
        return true;
    }
}
