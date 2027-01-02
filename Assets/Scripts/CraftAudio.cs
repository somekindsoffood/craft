using UnityEngine;

internal enum Cue
{
    Click, City, Tavern, Forge, Lord, Drill, Market, Build, Guild, Move,
    Battle, Customer, Work, Sold, Reward,
    FinishEquipment, FinishGem, FinishRune, FinishDecoration, ChestReveal, CommissionReward
}

// 主菜单和游戏共享播放器，切换场景时继续当前乐段。独立限流避免多队同帧移动时叠音。
internal static class CraftAudio
{
    private static AudioSource music, effects;
    private static readonly AudioClip[] clips = new AudioClip[(int)Cue.CommissionReward+1];
    private static readonly float[] next = new float[clips.Length];
    private static readonly float[] levels = { .24f,.52f,.54f,.5f,.52f,.48f,.44f,.48f,.54f,.28f,.67f,.54f,.4f,.48f,.54f, .81f,.42f,.32f,.44f,.46f,.54f };
    private static int step;
    private static int rewardFrame=-1;
    internal static AudioClip LoadMusic()
    {
        var march = Resources.Load<AudioClip>("Audio/AnvilMarch");
        return march != null ? march : Resources.Load<AudioClip>("Audio/Wayfarers");
    }

    internal static void Start()
    {
        if (!Application.isPlaying || Application.isBatchMode || music != null) return;
        var player = new GameObject("工坊乐声");
        Object.DontDestroyOnLoad(player);
        music = player.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.loop = true;
        music.volume = .48f;
        music.clip = LoadMusic();
        effects = player.AddComponent<AudioSource>();
        effects.playOnAwake = false;
        System.Array.Clear(next,0,next.Length);
        if (music.clip != null) music.Play();
    }

    internal static void Play(Cue cue)
    {
        if (effects == null) return;
        // 领奖、揭晓时屏蔽同次点击的普通按键声。教学和委托可能在同一帧一起完成。
        if (cue==Cue.Click && rewardFrame==Time.frameCount) return;
        int i = (int)cue;
        float now = Time.unscaledTime;
        if (now < next[i]) return;
        if(cue is Cue.CommissionReward or Cue.ChestReveal) rewardFrame=Time.frameCount;
        next[i] = now + (cue switch { Cue.Click => .055f, Cue.Move => .18f, Cue.Work => .45f,
            Cue.CommissionReward => .45f, Cue.ChestReveal => .075f,
            Cue.Customer => 1f, Cue.Battle => 1f, _ => .22f });
        if (clips[i] == null) clips[i] = Resources.Load<AudioClip>("Audio/"+cue);
        if (clips[i] != null)
            effects.PlayOneShot(clips[i],levels[i]*(cue==Cue.Move && ++step%2==0 ? .78f : 1f));
    }

    // IMGUI 在成功释放按钮后消费 MouseUp。空白地图点击、拖动滑杆不产生按键声。
    internal static int BeginClick()
    {
        var ev = Event.current;
        return ev.type == EventType.MouseUp && ev.button == 0 ? GUIUtility.hotControl : 0;
    }

    internal static void EndClick(int control)
    {
        if (control != 0 && GUIUtility.hotControl == 0 && Event.current.type == EventType.Used)
            Play(Cue.Click);
    }
}
