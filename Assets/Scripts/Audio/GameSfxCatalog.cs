using UnityEngine;

public enum GameSfxCue
{
    FootstepGrass, FootstepRock, Jump, Landing, Claws, Scythe, Sword, Axe,
    Impact, BiteLunge, BiteHit, PlayerHurt, PlayerDeath, EnemyHurt, EnemyDeath,
    Heal, Forge, Unequip, Break, Hover, Confirm, Back, Pause, Continue, Denied
}

[CreateAssetMenu(menuName = "Born Into Red/SFX Catalog")]
public sealed class GameSfxCatalog : ScriptableObject
{
    [System.Serializable]
    public sealed class Entry
    {
        [SerializeField] private GameSfxCue cue;
        [SerializeField] private AudioClip clip;
        [SerializeField, Range(0f, 1f)] private float gain = 0.4f;
        [SerializeField, Range(0.5f, 2f)] private float pitch = 1f;
        [SerializeField, Range(0f, 0.15f)] private float variation = 0.03f;
        [SerializeField, Min(0f)] private float cooldown = 0.05f;
        [SerializeField, Range(0, 10)] private int priority = 5;
        public GameSfxCue Cue => cue;
        public AudioClip Clip => clip;
        public float Gain => gain;
        public float Pitch => pitch;
        public float Variation => variation;
        public float Cooldown => cooldown;
        public int Priority => priority;
    }
    [SerializeField] private Entry[] entries;
    public bool TryGet(GameSfxCue cue, out Entry entry)
    {
        if (entries != null) foreach (var candidate in entries)
            if (candidate != null && candidate.Cue == cue) { entry = candidate; return candidate.Clip != null; }
        entry = null; return false;
    }
}
