#if UNITY_EDITOR
using System.Collections;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Enemies;
using TheLastBeat.VFX;
using TheLastBeat.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.LowLevel;

namespace TheLastBeat.DebugTools
{
    /// <summary>
    /// Prueba automática de las mecánicas de la fase 2 en Play, para correr en batchmode sobre Test_Fase2
    /// (menú de editor: Fase2TestSetup / comando en el README de la tarea). Escribe el resultado en
    /// Logs/fase2_probe.txt y cierra Unity con código 0 si todo pasó. Solo existe en el editor.
    /// </summary>
    public class Fase2Probe : MonoBehaviour
    {
        public const string ReportPath = "Logs/fase2_probe.txt";
        private readonly StringBuilder report = new StringBuilder();
        private int failures;

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(1f); // deja que NavMesh y agentes se asienten
            Fase2DebugKeysAccess.Prepare();
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.AutoCast = false; // sus Notas ensuciarían los daños medidos
            yield return Control();
            yield return Status();
            yield return Companions();
            yield return StatusVfx(); // al final: deja un efecto de prueba en el pool de Vfx
            report.AppendLine(failures == 0 ? "RESULTADO: TODO BIEN" : $"RESULTADO: {failures} FALLOS");
            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        private void Update()
        {
            // Si una excepción corta la corrutina, no se queda colgado: escribe lo que hubo y sale con error.
            if (Time.realtimeSinceStartup < 420f) return;
            report.AppendLine("FALLA la prueba no terminó a tiempo (¿una excepción? mira la consola)");
            System.IO.File.WriteAllText(ReportPath, report.ToString());
            EditorApplication.Exit(1);
        }

        private void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "OK    " : "FALLA ") + what);
            if (!ok) failures++;
        }

        private EnemySoldier Spawn(Vector3 at)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Soldado.prefab");
            GameObject go = Instantiate(prefab, at, Quaternion.identity);
            EnemySoldier s = go.GetComponent<EnemySoldier>();
            s.ResetForSpawn(at, Quaternion.identity);
            return s;
        }

        // El efecto definitivo de un estado se engancha solo cuando existe su prefab en la biblioteca.
        private IEnumerator StatusVfx()
        {
            var library = Resources.Load<VfxLibrary>("VfxLibrary");
            VfxLibrary.Entry entry = library.Get(VfxKind.StunStars);
            Check(entry != null && entry.prefab == null, "StunStars sin prefab al empezar");

            var fake = new GameObject("FakeStunStars");
            fake.SetActive(false);
            fake.AddComponent<PooledEffect>(); // trae su ParticleSystem
            var main = fake.GetComponent<ParticleSystem>().main;
            main.duration = 0.2f;
            main.startLifetime = 0.2f;
            entry.prefab = fake.GetComponent<PooledEffect>();
            try
            {
                EnemySoldier e = Spawn(new Vector3(0f, 0f, 12f));
                e.Health.SetMaxHealth(100000f, true);
                yield return null;
                e.Stun(1f);
                yield return null;
                PooledEffect shown = e.GetComponentInChildren<PooledEffect>();
                Check(shown != null && shown.gameObject.activeSelf, "con prefab en la biblioteca, el aturdido muestra el efecto definitivo");
                Check(e.transform.Find("Estado_Stun") == null, "y no la esfera provisional");
                yield return new WaitForSeconds(1.6f);
                Check(e.GetComponentInChildren<PooledEffect>() == null, "al terminar el estado el efecto vuelve al pool");
            }
            finally
            {
                entry.prefab = null; // no deja la biblioteca modificada
                Destroy(fake);
            }
        }

        private static void KillAllEnemies()
        {
            foreach (EnemySoldier e in FindObjectsByType<EnemySoldier>(FindObjectsSortMode.None))
            {
                if (e.IsDead) continue;
                e.Health.SetMaxHealth(1f, true); // algunos de las pruebas tienen 100000 de vida
                e.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Neutral, e.transform.position, Vector3.zero));
            }
        }

        private static float Flat(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        // La base de IA de compañeros (tarea 51): puestos, huida, tanque, habilidades y caída.
        private IEnumerator Companions()
        {
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f); // los muertos se hunden y salen de la escena

            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            CompanionBrain mage = null, rock = null;
            foreach (CompanionBrain b in CompanionBrain.All)
            {
                if (b.name == "Aprendiz") mage = b;
                if (b.name == "Roca") rock = b;
            }

            Check(mage != null && rock != null, "hay un compañero a distancia y un tanque");
            if (mage == null || rock == null) yield break;

            // --- Puestos: cerca del caballero y sin amontonarse.
            var follow = new StringBuilder();
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForSeconds(0.5f);
                follow.AppendLine($"      t={i * 0.5f + 0.5f:0.0} caballero={knight.transform.position:0.0} " +
                                  $"distancia: pos={mage.transform.position:0.0} est={mage.State} vel={mage.Agent.velocity.magnitude:0.0} parado={mage.Agent.isStopped} path={mage.Agent.pathStatus} slot={mage.Slot:0.0} | " +
                                  $"tanque={rock.transform.position:0.0} est={rock.State} vel={rock.Agent.velocity.magnitude:0.0} parado={rock.Agent.isStopped} slot={rock.Slot:0.0}");
            }
            float mageDist = Flat(mage.transform.position, knight.transform.position);
            float rockDist = Flat(rock.transform.position, knight.transform.position);
            if (mageDist > mage.Role.followDistance + mage.Role.tolerance + 1.5f || rockDist > rock.Role.followDistance + rock.Role.tolerance + 1.5f) report.Append(follow);
            Check(mageDist <= mage.Role.followDistance + mage.Role.tolerance + 1.5f, $"el de distancia queda junto al caballero ({mageDist:0.0} m)");
            Check(rockDist <= rock.Role.followDistance + rock.Role.tolerance + 1.5f, $"el tanque queda junto al caballero ({rockDist:0.0} m)");
            Check(Flat(mage.transform.position, rock.transform.position) >= 1.5f, "no se amontonan entre ellos");
            Check(Flat(mage.transform.position, bard.transform.position) >= 1.2f && Flat(rock.transform.position, bard.transform.position) >= 1.2f,
                  "tampoco con Lira");

            // --- Huida del de distancia (el enemigo está aturdido: solo cuenta la distancia).
            EnemySoldier near = Spawn(mage.transform.position + mage.transform.right * 2f);
            near.Health.SetMaxHealth(100000f, true);
            near.Stun(4f);
            float start = Flat(near.transform.position, mage.transform.position);
            yield return new WaitForSeconds(1.5f);
            Check(Flat(near.transform.position, mage.transform.position) > start + 1f, "el de distancia se aleja de un enemigo cercano");
            Check(mage.State == CompanionBrain.BrainState.Fleeing || Flat(near.transform.position, mage.transform.position) > mage.Role.dangerRadius * 0.8f,
                  "y entra en estado de huida");
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            // --- El tanque sale al encuentro de un enemigo cercano al grupo.
            // Junto al caballero (dentro de la correa del tanque) y lejos de las paredes de la arena.
            EnemySoldier foe = Spawn(knight.transform.position + new Vector3(2f, 0f, 3f));
            foe.Health.SetMaxHealth(100000f, true);
            float foeStart = Flat(foe.transform.position, rock.transform.position);
            var trace = new StringBuilder();
            for (int i = 0; i < 6; i++)
            {
                foe.Stun(4f);
                yield return new WaitForSeconds(0.5f);
                var ag = rock.Agent;
                trace.AppendLine($"      t={i * 0.5f + 0.5f:0.0} tanque={rock.transform.position:0.0} dest={ag.destination:0.0} vel={ag.velocity.magnitude:0.0} " +
                                 $"parado={ag.isStopped} path={ag.pathStatus} estado={rock.State} enemigo={foe.transform.position:0.0} " +
                                 $"caballero={knight.transform.position:0.0} bloqueos={rock.IsMoveLocked} aturdido={rock.IsStunned}");
            }
            float foeEnd = Flat(foe.transform.position, rock.transform.position);
            if (!(foeEnd < foeStart - 1f || foeEnd <= rock.Role.engageStopDistance + 1.5f)) report.Append(trace);
            Check(foeEnd < foeStart - 1f || foeEnd <= rock.Role.engageStopDistance + 1.5f,
                  $"el tanque va hacia el enemigo ({foeStart:0.0} m → {foeEnd:0.0} m, estado {rock.State})");
            Check(rock.State == CompanionBrain.BrainState.Engaging, $"y queda en estado Engaging ({rock.State})");

            // --- Habilidad: casteo, quietud, recarga.
            CompanionAbilityCaster caster = mage.GetComponent<CompanionAbilityCaster>();
            float hp = foe.Health.CurrentHealth;
            Vector3 pos = mage.transform.position;
            bool released = false, cancelled = false;
            caster.Released += _ => released = true;
            caster.Cancelled += _ => cancelled = true;
            Vector3 aim = foe.transform.position;
            Check(caster.TryUse(0, aim), "empieza el casteo");
            Check(caster.IsCasting && mage.IsMoveLocked, "castea y queda quieto");
            Check(!caster.TryUse(0, aim), "no puede lanzar otra mientras castea");
            yield return new WaitForSeconds(0.7f);
            Check(!released && foe.Health.CurrentHealth >= hp, "el efecto no sale antes de terminar el casteo");
            Check(Flat(mage.transform.position, pos) < 0.2f, "no se mueve mientras castea");
            yield return new WaitForSeconds(1.3f);
            Check(released && foe.Health.CurrentHealth <= hp - 25f, $"sale el efecto al terminar (vida {hp:0} → {foe.Health.CurrentHealth:0})");
            Check(!mage.IsMoveLocked, "se suelta al terminar");
            Check(!caster.IsReady(0) && !caster.TryUse(0, aim), "queda en recarga");
            yield return new WaitForSeconds(4f);
            Check(caster.IsReady(0), "la recarga termina");

            // --- Un golpe que interrumpe cancela el casteo; uno que no, no.
            hp = foe.Health.CurrentHealth;
            Check(caster.TryUse(0, aim), "vuelve a castear");
            yield return new WaitForSeconds(0.4f);
            mage.Health.TakeDamage(DamageInfo.Create(1f, null, Team.Demons, mage.transform.position, Vector3.zero, 0f, false));
            Check(caster.IsCasting, "un golpe que no interrumpe no cancela el casteo");
            mage.Health.TakeDamage(DamageInfo.Create(1f, null, Team.Demons, mage.transform.position, Vector3.zero, 0f, true));
            Check(!caster.IsCasting && cancelled && !mage.IsMoveLocked, "un golpe que interrumpe cancela el casteo y la suelta");
            yield return new WaitForSeconds(2f);
            Check(foe.Health.CurrentHealth >= hp - 0.1f, "el casteo cancelado no hace daño");

            // --- Aturdido no castea y se cancela.
            yield return new WaitForSeconds(1.5f);
            Check(caster.TryUse(0, aim), "castea otra vez");
            mage.GetComponent<StatusEffects>().Stun(1f);
            yield return null;
            Check(!caster.IsCasting, "aturdirlo cancela el casteo");
            Check(!caster.TryUse(0, aim), "aturdido no puede lanzar nada");
            yield return new WaitForSeconds(1.2f);

            // --- Caída: el tanque queda fuera de combate, no es derrota y los enemigos dejan de ir por él.
            bool fell = false, defeated = false;
            rock.Fell += _ => fell = true;
            rock.Defeated += _ => defeated = true;
            KillAllEnemies();
            rock.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Demons, rock.transform.position, Vector3.zero));
            Check(rock.IsDown && fell, "el tanque cae y avisa (Fell)");
            Check(!defeated, "su caída no es derrota");
            Check(!HeroTargets.IsAlive(rock.Health), "los enemigos ya no lo toman como objetivo");
            Check(!mage.IsDown, "los demás siguen en pie");
        }

        // Que el juego se pueda jugar: el caballero responde al teclado y la cámara lo sigue.
        private IEnumerator Control()
        {
            PlayerController knight = FindFirstObjectByType<PlayerController>();
            // En batchmode la ventana no tiene foco y el Input System ignoraría el teclado de prueba.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            Application.runInBackground = true;
            Keyboard keyboard = InputSystem.AddDevice<Keyboard>();
            Vector3 start = knight.transform.position;
            Vector3 camStart = Camera.main.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSeconds(1.2f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSeconds(0.8f);
            Vector3 moved = knight.transform.position - start;
            Check(moved.magnitude > 2f, $"el caballero se mueve con W ({moved.magnitude:0.0} m)");
            Check((Camera.main.transform.position - camStart).magnitude > 1.5f, "la cámara sigue al caballero");
            Check(Camera.main.GetComponent<Unity.Cinemachine.CinemachineBrain>() != null, "la cámara tiene CinemachineBrain");
            Check(FindFirstObjectByType<TheLastBeat.UI.GameHud>() != null, "hay HUD");
            Capture("Logs/fase2_game.png");
            InputSystem.RemoveDevice(keyboard);
        }

        private static void Capture(string path)
        {
            Camera cam = Camera.main;
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            cam.targetTexture = null;
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.Destroy(rt);
            Object.Destroy(tex);
        }

        private IEnumerator Status()
        {
            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            Check(knight != null && bard != null, "hay caballero y bardo");

            // --- Aturdir
            EnemySoldier a = Spawn(new Vector3(8f, 0f, 8f));
            StatusEffects sa = a.GetComponent<StatusEffects>();
            Check(sa != null, "el soldado tiene StatusEffects (prefab)");
            int started = 0, ended = 0;
            sa.Started += k => { if (k == StatusKind.Stun) started++; };
            sa.Ended += k => { if (k == StatusKind.Stun) ended++; };
            yield return null;
            a.Stun(1.5f);
            Check(a.State == EnemySoldier.SoldierState.Stunned, "Stun deja al soldado aturdido");
            Vector3 before = a.transform.position;
            yield return new WaitForSeconds(1f);
            Check((a.transform.position - before).sqrMagnitude < 0.01f, "aturdido no se mueve");
            yield return new WaitForSeconds(1f);
            Check(a.State != EnemySoldier.SoldierState.Stunned, "sale del aturdimiento al acabar el tiempo");
            Check(started == 1 && ended == 1, $"eventos Started/Ended del aturdimiento (started={started}, ended={ended})");

            // --- Tope de duración
            sa.Stun(100f);
            Check(sa.Remaining(StatusKind.Stun) <= 4.01f, $"el aturdimiento tiene tope ({sa.Remaining(StatusKind.Stun):0.0} s)");
            sa.Stun(0.5f);
            Check(sa.Remaining(StatusKind.Stun) > 3f, "una duración más corta no acorta el aturdimiento");
            sa.Clear(StatusKind.Stun);
            Check(!sa.IsStunned, "Clear quita el aturdimiento");

            // --- Ralentizar
            NavMeshAgent agent = a.GetComponent<NavMeshAgent>();
            float baseSpeed = agent.speed;
            sa.Slow(0.5f, 2f);
            yield return null;
            Check(Mathf.Abs(agent.speed - baseSpeed * 0.5f) < 0.05f, $"ralentizar 50 %: {agent.speed:0.00} de {baseSpeed:0.00}");
            sa.Slow(0.2f, 2f);
            Check(Mathf.Abs(sa.SpeedMultiplier - 0.5f) < 0.01f, "manda la ralentización más fuerte");
            sa.Clear(StatusKind.Slow);
            yield return null;
            Check(Mathf.Abs(agent.speed - baseSpeed) < 0.05f, "la velocidad vuelve a la normal");

            // --- Quemar
            EnemySoldier b = Spawn(new Vector3(-8f, 0f, 8f));
            StatusEffects sb = b.GetComponent<StatusEffects>();
            b.Stun(10f);
            float hp = b.Health.CurrentHealth;
            sb.Burn(8f, 3f, null, Team.Heroes);
            yield return new WaitForSeconds(3.3f);
            float lost = hp - b.Health.CurrentHealth;
            Check(Mathf.Abs(lost - 24f) < 5f, $"quemadura: 8 por segundo durante 3 s = {lost:0.0} de 24");
            Check(!sb.IsBurning, "la quemadura termina sola");

            // --- La quemadura no corta la canción de Lira
            SongBuff song = bard.GetComponent<SongBuff>();
            bool cut = false;
            if (song != null) song.OnInterrupted += _ => cut = true;
            StatusEffects sbard = bard.GetComponent<StatusEffects>();
            Check(sbard != null, "la bardo tiene StatusEffects (prefab)");
            float bardHp = bard.Health.CurrentHealth;
            sbard.Burn(8f, 2f, null, Team.Demons);
            yield return new WaitForSeconds(2.3f);
            Check(bard.Health.CurrentHealth < bardHp, "la quemadura le baja vida a Lira");
            Check(!cut, "la quemadura no corta la canción");

            // --- Provocar
            EnemySoldier c = Spawn(knight.transform.position + new Vector3(0f, 0f, 3f)); // el caballero está más cerca
            StatusEffects sc = c.GetComponent<StatusEffects>();
            c.Health.SetMaxHealth(100000f, true);
            sc.Taunt(bard.Health, 2f);
            yield return new WaitForSeconds(0.8f);
            Check(c.Target == bard.Health, "provocado va por Lira aunque el caballero esté más cerca");
            yield return new WaitForSeconds(2f);
            Check(!sc.IsTaunted, "la provocación termina sola");

            // --- Héroes aturdidos
            StatusEffects sk = knight.GetComponent<StatusEffects>();
            Check(sk != null, "el caballero tiene StatusEffects (prefab)");
            sk.Stun(1f);
            Check(!knight.CanMove && knight.IsStunned, "el caballero aturdido no puede moverse");
            yield return new WaitForSeconds(1.2f);
            Check(knight.CanMove, "el caballero se recupera");
            sbard.Stun(1f);
            Check(bard.IsStunned, "Lira aturdida");
            yield return new WaitForSeconds(1.2f);
            Check(!bard.IsStunned, "Lira se recupera");

            // --- Muerte y pool limpian los estados
            EnemySoldier d = Spawn(new Vector3(0f, 0f, -10f));
            StatusEffects sd = d.GetComponent<StatusEffects>();
            sd.Burn(1f, 3f);
            sd.Slow(0.3f, 3f);
            d.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Heroes, d.transform.position, Vector3.zero));
            Check(!sd.IsBurning && !sd.IsSlowed, "al morir se limpian los estados");
        }
    }

    /// <summary>Puente para dejar a los héroes sin aliados raros antes de la prueba.</summary>
    internal static class Fase2DebugKeysAccess
    {
        public static void Prepare()
        {
            foreach (var d in Object.FindObjectsByType<Fase2DebugKeys>(FindObjectsSortMode.None)) d.enabled = false;
        }
    }
}
#endif
