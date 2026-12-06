using UnityEngine;

namespace TheLastBeat.Companions
{
    /// <summary>
    /// Cómo se comporta un compañero de la IA (tarea 51): dónde se coloca respecto al caballero, de qué huye y a quién va a
    /// buscar. Es un ScriptableObject: cada rol (apoyo, daño a distancia y tanque) es un asset en ScriptableObjects/Companions
    /// y se afina sin tocar código. Crear uno nuevo: Create > The Last Beat > Rol de compañero.
    /// </summary>
    [CreateAssetMenu(menuName = "The Last Beat/Rol de compañero", fileName = "Rol")]
    public class CompanionRole : ScriptableObject
    {
        public enum Behavior
        {
            /// <summary>Se queda atrás y huye de los enemigos (Lira).</summary>
            Support,
            /// <summary>Se queda a distancia y se aleja si alguien se le acerca (Brasa).</summary>
            Ranged,
            /// <summary>Sale al encuentro de los enemigos que amenazan al grupo (Gromm).</summary>
            Tank
        }

        [Header("Presentación")]
        public string displayName = "Compañero";
        public Behavior behavior = Behavior.Support;

        [Header("Puesto junto al caballero")]
        [Tooltip("Distancia a la que se queda del caballero.")]
        [Min(0.5f)] public float followDistance = 4f;
        [Tooltip("Margen sobre el puesto antes de volver a moverse (evita que se agite).")]
        [Min(0f)] public float tolerance = 1f;
        [Tooltip("Si el caballero se acerca más que esto, se aparta para no estorbarle.")]
        [Min(0.1f)] public float minDistance = 2f;
        [Tooltip("Lado en que se coloca respecto a la espalda del caballero (grados, 0 = justo detrás; positivo = a la derecha).")]
        [Range(-150f, 150f)] public float slotAngle = 35f;
        [Min(0.1f)] public float followSpeed = 5f;
        [Tooltip("Cada cuántos segundos decide qué hacer.")]
        [Min(0.05f)] public float decisionInterval = 0.2f;

        [Header("Convivencia")]
        [Tooltip("Distancia mínima que respeta con otros compañeros y con la bardo, para no amontonarse.")]
        [Min(0f)] public float separation = 2.5f;

        [Header("Peligro")]
        [Tooltip("Si es verdadero, huye de los enemigos que entran en Danger Radius.")]
        public bool flees = true;
        [Min(0.5f)] public float dangerRadius = 5f;
        [Tooltip("Deja de huir cuando no hay enemigos dentro de este radio (mayor que Danger Radius).")]
        [Min(0.5f)] public float safeRadius = 7.5f;
        [Min(1f)] public float fleeDistance = 6f;
        [Min(0.1f)] public float fleeSpeed = 6f;
        [Tooltip("Cuánto prefiere huir hacia el caballero (0 = directo lejos del enemigo).")]
        [Range(0f, 2f)] public float leaderBias = 0.5f;
        [Tooltip("Lo más lejos del caballero que puede huir o salir a pelear.")]
        [Min(1f)] public float leashRadius = 9f;

        [Tooltip("Apoyo: cuando huye, busca refugio detrás del tanque (Gromm) en lugar de correr lejos del grupo.")]
        public bool seeksShelter;
        [Tooltip("Apoyo: a qué distancia detrás del tanque se coloca, en dirección opuesta al enemigo.")]
        [Min(0.5f)] public float shelterDistance = 2.2f;

        [Header("Combate")]
        [Tooltip("Tanque: radio en el que sale a buscar enemigos, alrededor suyo y de quienes protege.")]
        [Min(1f)] public float engageRadius = 7f;
        [Tooltip("Tanque: distancia a la que se detiene del enemigo.")]
        [Min(0.5f)] public float engageStopDistance = 1.8f;
        [Tooltip("A distancia: radio en el que busca enemigos para atacar.")]
        [Min(1f)] public float attackRange = 10f;

        [Tooltip("Tanque: se interpone entre los enemigos y los compañeros frágiles (Lira, Brasa) en lugar de ir por el enemigo más cercano.")]
        public bool guardAllies = true;
        [Tooltip("Tanque: a qué distancia del aliado se coloca, hacia el enemigo.")]
        [Min(0.5f)] public float guardDistance = 2.2f;
        [Tooltip("Tanque: un enemigo a menos de esto de un aliado frágil lo pone en peligro.")]
        [Min(1f)] public float guardRadius = 6f;

        [Header("Pista curativa de la bardo")]
        [Tooltip("Si es verdadero, cuando la bardo abre su Pista de baile puede ir a curarse en ella.")]
        public bool seeksHealingFloor;
        [Tooltip("Con menos vida que esta fracción (0 a 1) entra a la pista siempre.")]
        [Range(0f, 1f)] public float healFloorSureBelow = 0.4f;
        [Tooltip("Entre la fracción anterior y Ignore Above, entra con esta probabilidad (se tira una vez al abrirse la pista).")]
        [Range(0f, 1f)] public float healFloorChanceBelow = 0.6f;
        [Tooltip("Con más vida que esta fracción no entra.")]
        [Range(0f, 1f)] public float healFloorIgnoreAbove = 0.8f;

        [Header("Alcanzar al caballero")]
        [Tooltip("Cuánto más rápido corre cuando está muy lejos de su puesto (1 = nunca acelera).")]
        [Min(1f)] public float catchUpMaxMultiplier = 1.8f;
        [Tooltip("A cuántos metros de su puesto empieza a acelerar.")]
        [Min(0f)] public float catchUpStartDistance = 4f;
        [Tooltip("A cuántos metros de su puesto va al máximo.")]
        [Min(1f)] public float catchUpFullDistance = 12f;

        [Header("Atascos")]
        [Tooltip("Segundos parado y lejos de su puesto antes de teletransportarse junto al caballero, si no se le ve en pantalla.")]
        [Min(0.5f)] public float stuckTime = 4f;
        [Tooltip("Lo mismo, pero si el jugador lo está viendo: espera más para que no se note el salto.")]
        [Min(0.5f)] public float stuckTimeVisible = 8f;
        [Tooltip("Si el caballero está más lejos que esto, se teletransporta junto a él.")]
        [Min(5f)] public float teleportDistance = 25f;

        [Header("Objetivo de los enemigos")]
        [Tooltip("Si es verdadero, los enemigos la atacan (se registra en HeroTargets). Lira y el caballero ya lo son.")]
        public bool attackable = true;
        [Tooltip("Si es verdadero, que caiga es una derrota del nivel. Si no, queda fuera de combate y el nivel sigue.")]
        public bool lossIsDefeat;

        /// <summary>
        /// Un rol de apoyo con los valores de Rol_Apoyo, creado en tiempo de ejecución. Es solo un respaldo para un prefab de la bardo al
        /// que todavía no se le asignó el asset: el rol normal es el asset de ScriptableObjects/Companions.
        /// </summary>
        public static CompanionRole CreateSupport()
        {
            var r = CreateInstance<CompanionRole>();
            r.name = "Rol_Apoyo (respaldo)";
            r.displayName = "Apoyo";
            r.behavior = Behavior.Support;
            r.followDistance = 3.5f; r.tolerance = 0.75f; r.minDistance = 2f; r.slotAngle = 20f; r.followSpeed = 5.5f;
            r.dangerRadius = 5f; r.safeRadius = 7.5f; r.fleeDistance = 6f; r.fleeSpeed = 6.5f; r.leashRadius = 7f;
            r.lossIsDefeat = true; r.attackable = false; r.seeksShelter = true;
            return r;
        }

        private void OnValidate()
        {
            if (safeRadius < dangerRadius) safeRadius = dangerRadius + 1f;
        }
    }
}
