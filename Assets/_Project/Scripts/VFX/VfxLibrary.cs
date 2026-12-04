using System;
using UnityEngine;

namespace TheLastBeat.VFX
{
    /// <summary>Tipos de efecto del juego.</summary>
    public enum VfxKind
    {
        Impact,       // chispa azul al golpear
        ImpactHeavy,  // golpe fuerte: más chispas y una onda
        Spin,         // anillo que gira alrededor del caballero durante el giro
        Explosion,    // explosión final del giro
        Charge,       // estela de la embestida
        SongAura,     // aura morada del radio de la canción
        SongBreak,    // la canción se rompe

        // ---- Fase 2: los prefabs los entrega la línea C. Sin prefab en la biblioteca no pasa nada (no suena ni se ve).
        // Brasa (#63)
        SparkTrail,
        SparkImpact,
        FireballMark,
        FireballFlight,
        FireballExplosion,
        FireCurtain,
        Burning,
        // Gromm (#63)
        BeatWave,
        QuakeRing,
        QuakeCracks,
        RockWallRise,
        RockWallCrumble,
        TauntMark,
        // Estados (#63)
        StunStars,
        SlowFrost,
        Silenced,
        // Arquero, bruto y Varkas (K4)
        ArrowTrail,
        ArrowImpact,
        ArrowRain,
        SmashImpact,
        ChargeDust,
        ChargeCrash,
        SweepTrail,
        LanceTrail,
        SilenceWave,
        LeapImpact,
        PhaseChange,
        EnemyDeath,
    }

    /// <summary>
    /// Los prefabs de efectos y cuántos se crean de antemano (tarea 33). Vive en Resources para que Vfx lo encuentre sin
    /// asignarlo en ninguna escena. Para cambiar un efecto basta con editar su prefab en VFX/Prefabs.
    /// </summary>
    [CreateAssetMenu(menuName = "The Last Beat/Biblioteca de efectos", fileName = "VfxLibrary")]
    public class VfxLibrary : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            public PooledEffect prefab;
            [Tooltip("Cuántos se crean de antemano para no instanciar durante el combate.")]
            [Min(1)] public int prewarm = 4;
        }

        public Entry impact = new Entry { prewarm = 12 };
        public Entry impactHeavy = new Entry { prewarm = 6 };
        public Entry spin = new Entry { prewarm = 2 };
        public Entry explosion = new Entry { prewarm = 3 };
        public Entry charge = new Entry { prewarm = 2 };
        public Entry songAura = new Entry { prewarm = 2 };
        public Entry songBreak = new Entry { prewarm = 3 };

        /// <summary>Un efecto de la fase 2 (todos los VfxKind desde SparkTrail). La entrada se crea sola: ver EnsureExtras.</summary>
        [Serializable]
        public class ExtraEntry
        {
            public VfxKind kind;
            public Entry entry = new Entry();
        }

        [Tooltip("Efectos de la fase 2: arrastra el prefab (con PooledEffect) a la entrada de su tipo.")]
        public System.Collections.Generic.List<ExtraEntry> extras = new System.Collections.Generic.List<ExtraEntry>();

        /// <summary>La entrada de un efecto, o null si ese tipo no está registrado (entonces no se reproduce nada).</summary>
        public Entry Get(VfxKind kind)
        {
            switch (kind)
            {
                case VfxKind.Impact: return impact;
                case VfxKind.ImpactHeavy: return impactHeavy;
                case VfxKind.Spin: return spin;
                case VfxKind.Explosion: return explosion;
                case VfxKind.Charge: return charge;
                case VfxKind.SongAura: return songAura;
                case VfxKind.SongBreak: return songBreak;
            }

            for (int i = 0; i < extras.Count; i++)
                if (extras[i] != null && extras[i].kind == kind) return extras[i].entry;
            return null;
        }

        /// <summary>
        /// Deja una entrada vacía por cada tipo de la fase 2 que falte, sin tocar las que ya tienen prefab. Así quien hace
        /// los efectos solo tiene que arrastrar su prefab. Lo llama el menú The Last Beat > Fase 2 > 3.
        /// Devuelve cuántas entradas añadió.
        /// </summary>
        public int EnsureExtras()
        {
            int added = 0;
            foreach (VfxKind kind in Enum.GetValues(typeof(VfxKind)))
            {
                if (kind <= VfxKind.SongBreak || Get(kind) != null) continue;
                extras.Add(new ExtraEntry { kind = kind });
                added++;
            }

            return added;
        }
    }
}
