#if UNITY_EDITOR
using System.Collections;
using System.Text;
using TheLastBeat.Combat;
using TheLastBeat.Companions;
using TheLastBeat.Companions.Abilities;
using TheLastBeat.Companions.Brasa;
using TheLastBeat.Companions.Gromm;
using TheLastBeat.Enemies.Boss;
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
            // Brasa espera apagada hasta sus pruebas: sus disparos ensuciarían los daños medidos antes.
            foreach (var b in FindObjectsByType<BrasaCompanion>(FindObjectsSortMode.None)) b.gameObject.SetActive(false);
            // Gromm no golpea ni provoca hasta sus propias pruebas: sus golpes ensuciarían los daños y estados medidos antes.
            foreach (var g in FindObjectsByType<GrommCompanion>(FindObjectsSortMode.None)) g.enabled = false;
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.AutoCast = false; // sus Notas ensuciarían los daños medidos
            // FASE2_SOLO=brasa corre solo las pruebas de Brasa (para iterar rápido); sin la variable corre todas.
            string only = System.Environment.GetEnvironmentVariable("FASE2_SOLO");
            if (only == "brasa")
            {
                yield return BrasaTests();
            }
            else if (only == "varkas")
            {
                yield return VarkasTests();
            }
            else if (only == "ajustes")
            {
                yield return AjustesTests();
            }
            else if (only == "vm")
            {
                yield return VarkasTests();
                yield return ModelAnimationTests();
            }
            else if (only == "modelos")
            {
                yield return ModelAnimationTests();
            }
            else if (only == "hud")
            {
                yield return HudTests();
            }
            else if (only == "bard")
            {
                yield return BardTests();
            }
            else
            {
                yield return Control();
                yield return Status();
                yield return Companions();
                yield return BardTests();
                yield return GrommTests();
                yield return BrasaTests();
                yield return VarkasTests();
                yield return ModelAnimationTests();
                yield return AjustesTests();
                yield return HudTests();
                yield return StatusVfx(); // al final: deja un efecto de prueba en el pool de Vfx
            }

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

        // El efecto de cada estado sale solo, sobre el Anclaje_Cabeza, con los prefabs que trae la biblioteca. No la modifica.
        private IEnumerator StatusVfx()
        {
            var library = Resources.Load<VfxLibrary>("VfxLibrary");
            VfxLibrary.Entry entry = library.Get(VfxKind.StunStars);
            Check(entry != null && entry.prefab != null, "StunStars tiene su prefab en la biblioteca");

            EnemySoldier e = Spawn(new Vector3(0f, 0f, 12f));
            e.Health.SetMaxHealth(100000f, true);
            Transform anchor = e.transform.Find(StatusEffectVfx.AnchorName);
            Check(anchor != null, "el soldado trae su Anclaje_Cabeza");
            yield return null;
            e.Stun(1f);
            yield return null;
            PooledEffect shown = e.GetComponentInChildren<PooledEffect>();
            Check(shown != null && shown.gameObject.activeSelf && anchor != null && shown.transform.IsChildOf(anchor),
                "el aturdido muestra las estrellas sobre el Anclaje_Cabeza");
            Check(e.transform.Find("Estado_Stun") == null, "y no la esfera provisional");
            // 1 s de aturdimiento y hasta 1,2 s en apagarse después de Vfx.Stop.
            yield return new WaitForSeconds(2.8f);
            Check(e.GetComponentInChildren<PooledEffect>() == null, "al terminar el estado el efecto vuelve al pool");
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

        private static void toToThreatFlat(ref Vector3 v)
        {
            v.y = 0f;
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
                if (b.name == "Gromm") rock = b;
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
            Check(Flat(mage.transform.position, bard.transform.position) >= 0.9f && Flat(rock.transform.position, bard.transform.position) >= 0.9f,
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
            // Con aliados frágiles cerca prefiere interponerse a ir por el enemigo: aquí basta con que salga a pelear.
            Check(rock.State == CompanionBrain.BrainState.Engaging,
                  $"el tanque sale a pelear ({foeStart:0.0} m a {foeEnd:0.0} m del enemigo, estado {rock.State})");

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
        }

        // Gromm (tarea 53): interponerse, Temblor, Muro de roca, Golpe de compás, API del nivel y caída.
        private IEnumerator GrommTests()
        {
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            GrommCompanion gromm = FindFirstObjectByType<GrommCompanion>();
            Check(gromm != null, "hay un Gromm en la escena");
            if (gromm == null) yield break;
            CompanionBrain rock = gromm.Brain;
            CompanionBrain mage = null;
            foreach (CompanionBrain other in CompanionBrain.All) if (other.name == "Aprendiz") mage = other;
            CompanionAbilityCaster caster = gromm.GetComponent<CompanionAbilityCaster>();
            gromm.enabled = true;
            gromm.RequireSong = false;
            Check(gromm.State == GrommCompanion.GrommState.Following && !rock.Paused, "Gromm empieza siguiendo al caballero");

            // --- Se interpone entre un enemigo y Lira.
            Vector3 away = (bard.transform.position - gromm.transform.position).normalized;
            EnemySoldier threat = Spawn(bard.transform.position + away * 3.5f); // al lado contrario de Gromm
            threat.Health.SetMaxHealth(100000f, true);
            // Lira huye del enemigo, así que se mide el movimiento de Gromm: sale a interponerse (Engaging) y se acerca al enemigo.
            // Lira y el Aprendiz se quedan quietos (si no, huyen del enemigo aturdido y dejan de estar en peligro).
            bard.AddMoveLock();
            mage.AddMoveLock();
            float startDistance = Flat(gromm.transform.position, threat.transform.position);
            float minDistance = startDistance;
            bool engaged = false;
            var guardTrace = new StringBuilder();
            for (int i = 0; i < 8; i++)
            {
                threat.Stun(4f);
                yield return new WaitForSeconds(0.5f);
                engaged |= rock.State == CompanionBrain.BrainState.Engaging;
                bool guard = rock.FindGuardPoint(out Vector3 gp, out Transform gt);
                guardTrace.AppendLine($"      t={i * 0.5f + 0.5f:0.0} gromm={gromm.transform.position:0.0} est={rock.State} pausado={rock.Paused} bloqueado={rock.IsMoveLocked} aturdido={rock.IsStunned} " +
                                      $"enemigos={rock.Enemies.Count} guardia={guard} punto={gp:0.0} lira={bard.transform.position:0.0} amenaza={threat.transform.position:0.0} caballero={knight.transform.position:0.0} " +
                                      $"casteando={caster.IsCasting} dest={rock.Agent.destination:0.0} parado={rock.Agent.isStopped}");
                minDistance = Mathf.Min(minDistance, Flat(gromm.transform.position, threat.transform.position));
            }

            float guardDist = float.MaxValue;
            foreach (Transform ally in new[] { bard.transform, mage.transform })
            {
                Vector3 toThreat = threat.transform.position - ally.position;
                toThreat.y = 0f;
                if (toThreat.magnitude > rock.Role.guardRadius || toThreat.magnitude < 0.1f) continue;
                Vector3 guardPoint = ally.position + toThreat.normalized * Mathf.Min(rock.Role.guardDistance, toThreat.magnitude);
                guardDist = Mathf.Min(guardDist, Flat(gromm.transform.position, guardPoint));
            }

            bard.RemoveMoveLock();
            mage.RemoveMoveLock();
            bool interposed = engaged && guardDist <= 1.8f;
            if (!interposed) report.Append(guardTrace);
            Check(interposed,
                  $"Gromm se interpone entre el enemigo y un frágil ({guardDist:0.0} m de su punto de guardia; el enemigo estaba a {startDistance:0.0} m)");
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            // --- Temblor: con 3 enemigos cerca los aturde.
            var group = new EnemySoldier[3];
            for (int i = 0; i < group.Length; i++)
            {
                float angle = i * 2.1f;
                group[i] = Spawn(gromm.transform.position + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 2.6f);
                group[i].Health.SetMaxHealth(100000f, true);
            }

            bool quaked = false;
            caster.Released += a => { if (a is QuakeAbility) quaked = true; };
            yield return new WaitForSeconds(1.8f);
            int stunned = 0;
            foreach (EnemySoldier e in group) if (e.GetComponent<StatusEffects>().IsStunned) stunned++;
            Check(quaked && stunned >= 2, $"con 3 enemigos cerca lanza el Temblor y los aturde ({stunned} de 3)");
            Check(!caster.IsReady(0), "el Temblor queda en recarga");
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            // --- Golpe de compás: daña y provoca.
            EnemySoldier near = Spawn(gromm.transform.position + gromm.transform.forward * 1.5f);
            near.Health.SetMaxHealth(100000f, true);
            near.Stun(4f);
            float hp = near.Health.CurrentHealth;
            yield return new WaitForSeconds(1.7f);
            Check(near.Health.CurrentHealth < hp - 10f, $"el Golpe de compás daña (vida {hp:0} a {near.Health.CurrentHealth:0})");
            Check(near.GetComponent<StatusEffects>().IsTaunted || near.Target == gromm.Health, "y provoca al enemigo golpeado");
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            // --- Muro de roca: ante un aviso de ataque a distancia.
            Vector3 attacker = bard.transform.position + (bard.transform.position - gromm.transform.position).normalized * 9f;
            GrommAI.BroadcastThreat(attacker, bard.Health);
            yield return new WaitForSeconds(2f);
            Check(RockWall.Active.Count == 1, $"levanta un Muro de roca ante el aviso ({RockWall.Active.Count})");
            Check(RockWall.Blocks(attacker, bard.transform.position), "el muro tapa la línea entre el atacante y Lira");
            Check(!caster.IsReady(1), "el muro queda en recarga");
            yield return new WaitForSeconds(9f); // 5 s de pie, 2 s más con la canción y 0,5 s cayendo
            Check(RockWall.Active.Count == 0, "el muro se derrumba solo");

            // --- API del nivel: MoveTo, HasArrived, Warp, Join.
            Vector3 target = knight.transform.position + new Vector3(4f, 0f, 0f);
            gromm.MoveTo(target);
            Check(gromm.State == GrommCompanion.GrommState.Cutscene && rock.Paused, "MoveTo lo deja en cinemática y sin cerebro");
            yield return new WaitForSeconds(4f);
            Check(gromm.HasArrived && Flat(gromm.transform.position, target) < 1.5f, "llega al punto");
            gromm.Warp(knight.transform.position + new Vector3(-4f, 0f, 0f));
            gromm.Join(knight.transform);
            Check(gromm.State == GrommCompanion.GrommState.Following && !rock.Paused && gromm.IsJoined, "Join lo devuelve al grupo");

            // --- Defender: no baja de 1 de vida.
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Heroes/Gromm.prefab");
            GameObject spare = Instantiate(prefab, new Vector3(-15f, 0f, -15f), Quaternion.identity);
            yield return null;
            GrommCompanion defender = spare.GetComponent<GrommCompanion>();
            defender.StartDefending();
            defender.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Demons, spare.transform.position, Vector3.zero));
            Check(!defender.Health.IsDead && defender.Health.CurrentHealth <= 1.01f, "defendiendo no puede morir (queda en 1 de vida)");
            Destroy(spare);

            // --- Caída: el tanque queda fuera de combate, no es derrota y los enemigos dejan de ir por él.
            bool fell = false, defeated = false;
            rock.Fell += _ => fell = true;
            rock.Defeated += _ => defeated = true;
            bool grommFell = false;
            gromm.Fell += () => grommFell = true;
            KillAllEnemies();
            rock.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Demons, rock.transform.position, Vector3.zero));
            Check(rock.IsDown && fell && grommFell && gromm.State == GrommCompanion.GrommState.Down, "Gromm cae y avisa (Fell)");
            Check(!defeated, "su caída no es derrota");
            Check(!HeroTargets.IsAlive(rock.Health), "los enemigos ya no lo toman como objetivo");
            Check(!mage.IsDown, "los demás siguen en pie");
        }

        // Brasa (tarea 54): Chispa, Bola de fuego, Cortina de fuego, cancelación, canción y caída.
        private IEnumerator BrasaTests()
        {
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            BrasaCompanion brasa = null;
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>()) if (b.gameObject.scene.IsValid()) brasa = b;
            Check(brasa != null, "hay una Brasa en la escena");
            if (brasa == null) yield break;
            brasa.gameObject.SetActive(true);
            brasa.transform.position = knight.transform.position + new Vector3(-3f, 0f, -3f);
            CompanionBrain brain = brasa.Brain;
            CompanionAbilityCaster caster = brasa.GetComponent<CompanionAbilityCaster>();
            BrasaAI ai = brasa.GetComponent<BrasaAI>();
            yield return new WaitForSeconds(2.5f);
            float dist = Flat(brasa.transform.position, knight.transform.position);
            Check(dist <= brain.Role.followDistance + brain.Role.tolerance + 2f, $"Brasa acompaña al caballero ({dist:0.0} m)");

            // --- Chispa: dispara sola al enemigo que se acerca.
            EnemySoldier target = Spawn(brasa.transform.position + new Vector3(0f, 0f, 8f));
            target.Health.SetMaxHealth(100000f, true);
            target.Stun(5f); // quieto a 8 m: si camina hasta Brasa le pega, ella huye o cae y la medición ya no es de la Chispa
            float hp = target.Health.CurrentHealth;
            bool sparkCooldown = false;
            caster.CooldownStarted += (slot, seconds) => { if (slot == 0) sparkCooldown = true; };
            yield return new WaitForSeconds(3f); // la Chispa sale 0,43 s después del trigger, como el clip de Brasa
            Check(target.Health.CurrentHealth <= hp - 11f, $"la Chispa le hace daño al enemigo (vida {hp:0} a {target.Health.CurrentHealth:0}; Brasa {brasa.transform.position}, estado {brain.State}, caída={brain.IsDown}, puede actuar={caster.CanAct}, lista={caster.IsReady(0)}, enemigo {target.transform.position}, IA={(ai != null && ai.enabled)}, pausada={brain.Paused})");
            Check(sparkCooldown, "la Chispa queda en recarga");
            KillAllEnemies();
            caster.ResetCooldowns(); // con el enemigo aturdido a la vista, Brasa también pudo gastar la Bola de fuego
            yield return new WaitForSeconds(1.2f);

            // --- Bola de fuego: marca en el suelo, vuelo y explosión sobre un grupo aturdido.
            var group = new EnemySoldier[3];
            Vector3 groupCenter = brasa.transform.position + new Vector3(0f, 0f, 7f);
            for (int i = 0; i < group.Length; i++)
            {
                group[i] = Spawn(groupCenter + new Vector3(Mathf.Cos(i * 2.1f), 0f, Mathf.Sin(i * 2.1f)) * 1.2f);
                group[i].Health.SetMaxHealth(100000f, true);
            }

            bool markSeen = false, fireballCast = false;
            caster.Released += a => { if (a is FireballAbility) fireballCast = true; };
            for (int i = 0; i < 8; i++)
            {
                foreach (EnemySoldier e in group) e.Stun(4f);
                yield return new WaitForSeconds(0.5f);
                foreach (var mark in FindObjectsByType<GroundMark>(FindObjectsSortMode.None)) markSeen |= mark.gameObject.activeInHierarchy;
                // Con el modelo de Kevin el aviso es su círculo de runas (BrasaFireballVfx), no la marca provisional.
                if (caster.IsCasting && caster.Current is FireballAbility && FindObjectsByType<TheLastBeat.Feedback.BrasaFireballVfx>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length > 0) markSeen = true;
            }

            int burned = 0;
            foreach (EnemySoldier e in group) if (e.Health.MaxHealth - e.Health.CurrentHealth >= 40f) burned++;
            Check(markSeen, $"durante el casteo se ve la marca en el suelo (Brasa {brasa.transform.position}, estado {brain.State}, caída={brain.IsDown}, puede actuar={caster.CanAct}, Bola lista={caster.IsReady(1)}, grupo {groupCenter}, IA={(ai != null && ai.enabled)}, aturdida={brasa.GetComponent<StatusEffects>().IsStunned}, vida {brasa.Health.CurrentHealth:0})");
            Check(fireballCast && burned >= 2, $"la Bola de fuego explota sobre el grupo ({burned} de 3 con 40 o más de daño)");
            Check(!caster.IsReady(1), "la Bola de fuego queda en recarga");

            // --- La IA pone la Cortina de fuego cuando un grupo se acerca a Lira (la Bola de fuego sigue en recarga).
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);
            bard.AddMoveLock();
            Vector3 fromBard = (bard.transform.position - brasa.transform.position);
            fromBard.y = 0f;
            Vector3 side = fromBard.sqrMagnitude < 0.01f ? Vector3.forward : fromBard.normalized;
            for (int i = 0; i < 3; i++)
            {
                EnemySoldier e = Spawn(bard.transform.position + side * 8f + Vector3.Cross(side, Vector3.up) * (i - 1) * 1.5f);
                e.Health.SetMaxHealth(100000f, true);
            }

            bool curtainSeen = false;
            for (int i = 0; i < 8; i++)
            {
                yield return new WaitForSeconds(0.4f);
                curtainSeen |= FlameCurtain.Active.Count > 0;
            }

            bard.RemoveMoveLock();
            Check(curtainSeen, "la IA enciende una Cortina de fuego entre el grupo y Lira");
            KillAllEnemies();
            yield return new WaitForSeconds(1.5f);

            // --- La Cortina quema y ralentiza (se lanza a mano, con la IA apagada).
            ai.enabled = false;
            yield return new WaitForSeconds(2f);
            while (!caster.IsReady(2)) yield return new WaitForSeconds(0.5f); // espera la recarga de la cortina que puso la IA
            // El enemigo aparece después de esperar y se mantiene aturdido: así no se aleja de la cortina.
            EnemySoldier burnTarget = Spawn(brasa.transform.position + new Vector3(0f, 0f, 6f));
            burnTarget.Health.SetMaxHealth(100000f, true);
            burnTarget.Stun(4f);
            StatusEffects fx = burnTarget.GetComponent<StatusEffects>();
            float hp0 = burnTarget.Health.CurrentHealth;
            Check(caster.TryUse(2, burnTarget.transform.position), "lanza la Cortina de fuego a mano");
            for (int i = 0; i < 5; i++) { burnTarget.Stun(4f); yield return new WaitForSeconds(0.5f); }
            Check(fx.IsBurning && fx.IsSlowed, "quien cruza la cortina arde y va más lento");
            for (int i = 0; i < 6; i++) { burnTarget.Stun(4f); yield return new WaitForSeconds(0.5f); }
            Check(hp0 - burnTarget.Health.CurrentHealth >= 8f, $"la quemadura le quita vida ({hp0 - burnTarget.Health.CurrentHealth:0.0})");
            KillAllEnemies();
            yield return new WaitForSeconds(7f); // la cortina se apaga sola
            Check(FlameCurtain.Active.Count == 0, "la cortina se apaga sola");

            // --- Un golpe que interrumpe cancela la Bola de fuego y quita la marca.
            while (!caster.IsReady(1)) yield return new WaitForSeconds(0.5f);
            Vector3 aim = brasa.transform.position + new Vector3(0f, 0f, 6f);
            Check(caster.TryUse(1, aim), "empieza a castear la Bola de fuego");
            yield return new WaitForSeconds(0.4f);
            brasa.Health.TakeDamage(DamageInfo.Create(1f, null, Team.Demons, brasa.transform.position, Vector3.zero, 0f, true));
            bool markLeft = false;
            foreach (var mark in FindObjectsByType<GroundMark>(FindObjectsSortMode.None)) markLeft |= mark.gameObject.activeInHierarchy;
            Check(!caster.IsCasting && !markLeft, "un golpe durante el casteo la cancela y quita la marca");

            // --- La canción: Brasa castea más rápido y con más área; Gromm no gana área.
            var effect = UnityEditor.AssetDatabase.LoadAssetAtPath<TheLastBeat.Buffs.BuffEffect>("Assets/_Project/ScriptableObjects/Buffs/PotenciacionDeCancion.asset");
            var brasaBuffs = brasa.GetComponent<TheLastBeat.Buffs.BuffReceiver>();
            GrommCompanion gromm = FindFirstObjectByType<GrommCompanion>();
            var grommBuffs = gromm.GetComponent<TheLastBeat.Buffs.BuffReceiver>();
            var grommCaster = gromm.GetComponent<CompanionAbilityCaster>();
            var key = new object();
            brasaBuffs.Apply(key, effect);
            grommBuffs.Apply(key, effect);
            Check(effect.castSpeedMultiplier >= 1.39f && Mathf.Approximately(caster.CastSpeedMultiplier, brasaBuffs.CastSpeedMultiplier) && caster.CastSpeedMultiplier > 1.3f,
                  $"con la canción Brasa castea más rápido (x{caster.CastSpeedMultiplier:0.00})");
            Check(Mathf.Approximately(caster.AreaMultiplier, brasaBuffs.AreaMultiplier) && caster.AreaMultiplier > 1.25f,
                  $"y con más área (x{caster.AreaMultiplier:0.00})");
            Check(Mathf.Approximately(grommCaster.AreaMultiplier, 1f), "pero la canción no agranda el área de Gromm");
            brasaBuffs.Remove(key);
            grommBuffs.Remove(key);

            // --- Caída: queda fuera de combate, no es derrota.
            bool fell = false, defeated = false;
            brain.Fell += _ => fell = true;
            brain.Defeated += _ => defeated = true;
            brasa.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Demons, brasa.transform.position, Vector3.zero));
            Check(brain.IsDown && fell, "Brasa cae y avisa (Fell)");
            Check(!defeated, "su caída no es derrota");
            Check(!HeroTargets.IsAlive(brasa.Health), "los enemigos ya no la toman como objetivo");
        }

        // ---------------------------------------------------------------- Modelos de Kevin: cada ataque pone su animación

        private static bool InState(Animator a, string state)
        {
            for (int layer = 0; layer < a.layerCount; layer++)
                if (a.GetCurrentAnimatorStateInfo(layer).IsName(state) || (a.IsInTransition(layer) && a.GetNextAnimatorStateInfo(layer).IsName(state))) return true;
            return false;
        }

        private IEnumerator ExpectState(Animator a, string state, float timeout, string label)
        {
            bool seen = false;
            for (float t = 0f; t < timeout && !seen; t += Time.deltaTime)
            {
                seen = InState(a, state);
                if (!seen) yield return null;
            }

            string clip = a.GetCurrentAnimatorClipInfo(0).Length > 0 ? a.GetCurrentAnimatorClipInfo(0)[0].clip.name : "-";
            Check(seen, $"{label}: el Animator entra en «{state}»" + (seen ? "" : $" (está en el clip «{clip}», parámetros activos: {ActiveParams(a)})"));
        }

        private static string ActiveParams(Animator a)
        {
            var sb = new StringBuilder();
            foreach (AnimatorControllerParameter p in a.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Bool && a.GetBool(p.nameHash)) sb.Append(p.name).Append(' ');
                if (p.type == AnimatorControllerParameterType.Float && p.name == "Speed") sb.Append("Speed=").Append(a.GetFloat(p.nameHash).ToString("0.0")).Append(' ');
            }

            return sb.ToString();
        }

        // ---------------------------------------------------------------- Ajustes de las pruebas del nivel (pista, íconos, alcance)

        private void RevivePartyNearKnight(PlayerController knight)
        {
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>())
                if (b.gameObject.scene.IsValid()) { b.gameObject.SetActive(true); b.Brain.Revive(knight.transform.position + new Vector3(-3f, 0f, -3f)); }
            foreach (var g in Resources.FindObjectsOfTypeAll<GrommCompanion>())
                if (g.gameObject.scene.IsValid()) { g.gameObject.SetActive(true); g.Revive(knight.transform.position + new Vector3(3f, 0f, -3f)); }
        }

        private static void MoveKnight(PlayerController knight, Vector3 position)
        {
            var body = knight.GetComponent<CharacterController>();
            if (body != null) body.enabled = false; // si no, el CharacterController deshace el cambio de posición
            knight.transform.position = position;
            if (body != null) body.enabled = true;
        }

        private IEnumerator AjustesTests()
        {
            KillAllEnemies();
            yield return new WaitForSeconds(0.5f);
            PlayerController knight = FindFirstObjectByType<PlayerController>();
            Health knightHealth = knight.GetComponent<Health>();
            knightHealth.SetMaxHealth(100000f, true);
            RevivePartyNearKnight(knight);
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            BrasaCompanion brasa = null;
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>()) if (b.gameObject.scene.IsValid() && b.gameObject.activeInHierarchy) brasa = b;
            GrommCompanion gromm = null;
            foreach (var g in Resources.FindObjectsOfTypeAll<GrommCompanion>()) if (g.gameObject.scene.IsValid() && g.gameObject.activeInHierarchy) gromm = g;
            BrasaAI brasaAi = brasa != null ? brasa.GetComponent<BrasaAI>() : null;
            if (brasaAi != null) brasaAi.enabled = false; // sin enemigos no lanzaría nada, pero así no hay azar
            yield return new WaitForSeconds(3f);

            // --- La Pista de baile cura a Brasa y a Gromm, y los heridos entran a ella.
            DanceFloorAbility floor = bard.GetComponent<DanceFloorAbility>();
            Check(floor != null, "la bardo tiene la Pista de baile");
            if (floor != null && brasa != null && gromm != null)
            {
                Vector3 center = knight.transform.position + new Vector3(6f, 0f, 0f);
                brasa.Health.TakeDamage(DamageInfo.Create(brasa.Health.MaxHealth * 0.7f, null, Team.Demons, brasa.transform.position, Vector3.zero));
                float brasaBefore = brasa.Health.CurrentHealth;
                float grommBefore = gromm.Health.CurrentHealth;
                bool brasaHealed = false;
                CombatEvents.Healed += (h, amount) => { if (h == brasa.Health) brasaHealed = true; };
                floor.DebugOpenAt(center);
                yield return new WaitForSeconds(3f);
                float brasaGap = Flat(brasa.transform.position, center);
                Check(brasaGap <= floor.FloorRadius, $"Brasa herida (30 % de vida) entra a la pista ({brasaGap:0.0} m del centro, radio {floor.FloorRadius:0.0})");
                Check(brasa.Brain.State == CompanionBrain.BrainState.Healing || !floor.IsFloorActive, "y su estado es Healing mientras dura");
                float grommGap = Flat(gromm.transform.position, center);
                Check(grommGap > floor.FloorRadius, $"Gromm con la vida llena no entra a la pista ({grommGap:0.0} m del centro)");
                yield return new WaitForSeconds(3.5f);
                Check(brasaHealed && brasa.Health.CurrentHealth > brasaBefore + 4f, $"la pista cura a Brasa ({brasaBefore:0} a {brasa.Health.CurrentHealth:0})");
                Check(Mathf.Approximately(gromm.Health.CurrentHealth, grommBefore) || gromm.Health.CurrentHealth >= grommBefore, "y Gromm no pierde vida");
                brasa.Health.Heal(brasa.Health.MaxHealth);
                yield return new WaitForSeconds(2f);
            }

            // --- El ícono dibujado por código sale solo en los estados sin efecto propio (quemado), y se apaga al terminar.
            EnemySoldier marked = Spawn(knight.transform.position + new Vector3(0f, 0f, 9f));
            marked.Health.SetMaxHealth(100000f, true);
            yield return null;
            StatusEffects states = marked.GetComponent<StatusEffects>();
            bool burnHasEffect = TheLastBeat.VFX.StatusEffectVfx.HasEffect(StatusKind.Burn);
            states.Burn(1f, 2f);
            marked.Stun(2f);
            yield return new WaitForSeconds(0.3f);
            Transform icon = marked.transform.Find("Estado_Burn");
            if (!burnHasEffect) Check(icon != null && icon.gameObject.activeSelf, "un estado sin efecto propio (quemado) muestra su ícono de estado");
            Transform stunIcon = marked.transform.Find("Estado_Stun");
            Check(!TheLastBeat.VFX.StatusEffectVfx.HasEffect(StatusKind.Stun) || stunIcon == null || !stunIcon.gameObject.activeSelf,
                "el aturdido, que ya tiene sus estrellas, no dibuja además el ícono");
            yield return new WaitForSeconds(2.2f);
            icon = marked.transform.Find("Estado_Burn");
            Check(icon == null || !icon.gameObject.activeSelf, "y el ícono se apaga al terminar el estado");
            KillAllEnemies();
            yield return new WaitForSeconds(0.5f);

            // --- Alcanzar al caballero corriendo, sin teletransportarse.
            NavMeshAgent bardAgent = bard.GetComponent<NavMeshAgent>();
            float baseSpeed = bard.Brain.Role.followSpeed;
            Vector3 start = bard.transform.position;
            MoveKnight(knight, start + new Vector3(0f, 0f, 16f));
            float topSpeed = 0f, biggestJump = 0f;
            Vector3 last = bard.transform.position;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime)
            {
                yield return null;
                topSpeed = Mathf.Max(topSpeed, bardAgent.speed);
                biggestJump = Mathf.Max(biggestJump, Flat(bard.transform.position, last));
                last = bard.transform.position;
            }

            Check(topSpeed > baseSpeed * 1.4f, $"la bardo acelera para alcanzar al caballero ({topSpeed:0.0} m/s; normal {baseSpeed:0.0})");
            Check(biggestJump < 1.5f, $"y corre, no se teletransporta (salto máximo de {biggestJump:0.00} m en un cuadro)");
            yield return new WaitForSeconds(6f);
            Check(bardAgent.speed < baseSpeed * 1.3f, $"al llegar vuelve a su velocidad normal ({bardAgent.speed:0.0} m/s)");
            MoveKnight(knight, start);
            yield return new WaitForSeconds(5f);

            // --- La arena reúne al grupo antes de cerrar la barricada.
            {
                Vector3 gate = knight.transform.position + new Vector3(0f, 0f, -30f);
                var barricadeGo = new GameObject("Probe_Barricada");
                barricadeGo.transform.position = gate;
                barricadeGo.AddComponent<BoxCollider>().size = new Vector3(2f, 2f, 0.5f);
                var obstacle = barricadeGo.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.size = new Vector3(2f, 2f, 0.5f);
                var barricade = barricadeGo.AddComponent<TheLastBeat.Level.Barricade>();
                var arenaGo = new GameObject("Probe_Arena");
                var arena = arenaGo.AddComponent<TheLastBeat.Level.ArenaEncounter>();
                var arenaObject = new SerializedObject(arena);
                SerializedProperty close = arenaObject.FindProperty("closeOnStart");
                close.arraySize = 1;
                close.GetArrayElementAtIndex(0).objectReferenceValue = barricade;
                arenaObject.ApplyModifiedPropertiesWithoutUndo();
                yield return null;

                // La bardo se queda lejos: tiene que correr hasta el caballero antes de que se cierre.
                bard.GetComponent<NavMeshAgent>().Warp(knight.transform.position + new Vector3(0f, 0f, -22f));
                float began = Time.time;
                arena.Begin();
                float closedAfter = -1f;
                for (float t = 0f; t < 8f; t += Time.deltaTime)
                {
                    yield return null;
                    if (barricade.IsClosed) { closedAfter = Time.time - began; break; }
                }

                float gap = Flat(bard.transform.position, knight.transform.position);
                Check(closedAfter >= 0f && closedAfter <= 4.5f, $"la barricada de la arena se cierra tras reunir al grupo ({closedAfter:0.0} s)");
                Check(gap <= 8.5f, $"con la bardo ya junto al caballero al cerrarse ({gap:0.0} m)");
                Destroy(barricadeGo);
                Destroy(arenaGo);
            }

            if (brasaAi != null) brasaAi.enabled = true;
        }

        // Cada variante del soldado debe dibujar un solo personaje: si el soldado heredado sigue activo se ven dos cuerpos superpuestos.
        private static int CharacterMeshes(GameObject go)
        {
            int n = 0;
            foreach (var r in go.GetComponentsInChildren<SkinnedMeshRenderer>(false)) if (r.enabled && r.gameObject.activeInHierarchy) n++;
            return n;
        }

        // El soldado heredado se destruye al nacer, y el destello al recibir daño pinta el cuerpo nuevo (no el soldado apagado).
        private IEnumerator InheritedModelChecks(GameObject go, string label)
        {
            yield return null;
            Check(go.transform.Find("Modelo_Soldado") == null, $"{label}: el soldado heredado ya no está en la jerarquía");
            Transform model = go.transform.Find("Modelo");
            var body = model != null ? model.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            Health health = go.GetComponent<Health>();
            health.SetMaxHealth(100000f, true);
            health.TakeDamage(DamageInfo.Create(5f, null, Team.Heroes, go.transform.position + Vector3.up, Vector3.zero));
            yield return null;
            Check(body != null && body.HasPropertyBlock(), $"{label}: al recibir daño destella el cuerpo del modelo de Kevin");
        }

        private GameObject SpawnPrefab(string path, Vector3 at)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject go = Instantiate(prefab, at, Quaternion.identity);
            EnemySoldier soldier = go.GetComponent<EnemySoldier>();
            if (soldier != null) soldier.ResetForSpawn(at, Quaternion.identity);
            return go;
        }

        private IEnumerator ModelAnimationTests()
        {
            KillAllEnemies();
            yield return new WaitForSeconds(0.5f);
            PlayerController knight = FindFirstObjectByType<PlayerController>();
            Health knightHealth = knight.GetComponent<Health>();
            knightHealth.SetMaxHealth(100000f, true);
            Vector3 around = knight.transform.position;

            // Las pruebas anteriores dejaron caídos a Brasa y a Gromm: se levantan antes de comprobar nada.
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>())
                if (b.gameObject.scene.IsValid()) { b.gameObject.SetActive(true); b.Brain.Revive(knight.transform.position + new Vector3(-3f, 0f, -3f)); }
            foreach (var g in Resources.FindObjectsOfTypeAll<GrommCompanion>())
                if (g.gameObject.scene.IsValid()) { g.gameObject.SetActive(true); g.Revive(knight.transform.position + new Vector3(3f, 0f, -3f)); }

            // Con el caballero quieto, la bardo y Brasa se acomodan y se quedan en su puesto (antes la bardo oscilaba sin parar).
            BardCompanion stillBard = FindFirstObjectByType<BardCompanion>();
            BrasaCompanion stillBrasa = null;
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>()) if (b.gameObject.scene.IsValid() && b.gameObject.activeInHierarchy) stillBrasa = b;
            yield return new WaitForSeconds(7f); // tras revivir a Gromm el grupo se reparte los puestos una vez; con el caballero quieto no vuelven a moverse
            Vector3 bardMin = stillBard.transform.position, bardMax = bardMin;
            Vector3 brasaStart = stillBrasa != null ? stillBrasa.transform.position : Vector3.zero;
            float bardTravelled = 0f, brasaTravelled = 0f;
            Vector3 lastBard = stillBard.transform.position, lastBrasa = brasaStart;
            var trace = new System.Text.StringBuilder();
            for (float t = 0f; t < 6f; t += 0.2f)
            {
                yield return new WaitForSeconds(0.2f);
                if (((int)(t * 5f)) % 5 == 0) trace.Append($"[t={t:0.0} bardo ({stillBard.transform.position.x:0.0},{stillBard.transform.position.z:0.0}) {stillBard.Brain.State}] ");
                bardTravelled += Flat(stillBard.transform.position, lastBard);
                lastBard = stillBard.transform.position;
                if (stillBrasa != null)
                {
                    brasaTravelled += Flat(stillBrasa.transform.position, lastBrasa);
                    lastBrasa = stillBrasa.transform.position;
                }
            }

            Check(bardTravelled < 1.0f, $"la bardo se queda quieta en su puesto con el caballero quieto (recorrió {bardTravelled:0.0} m en 6 s) {(bardTravelled < 1.0f ? "" : trace.ToString())}");
            if (stillBrasa != null) Check(brasaTravelled < 1.0f, $"Brasa se queda quieta en su puesto (recorrió {brasaTravelled:0.0} m en 6 s)");

            // Atascados sin camino: un muro que parte el NavMesh deja al caballero al otro lado (como la barricada de la plaza con el
            // caballero por el pasto). Los compañeros no encuentran ruta: tienen que llegar junto a él por su cuenta.
            {
                Vector3 start = stillBard.transform.position;
                var wall = new GameObject("Probe_MuroQueParteElNavMesh");
                wall.transform.position = start + new Vector3(0f, 0f, 6f);
                var obstacle = wall.AddComponent<NavMeshObstacle>();
                obstacle.shape = NavMeshObstacleShape.Box;
                obstacle.carving = true;
                obstacle.carveOnlyStationary = false;
                obstacle.size = new Vector3(300f, 6f, 1f);
                obstacle.center = new Vector3(0f, 3f, 0f);
                yield return new WaitForSeconds(1.5f);
                Vector3 across = start + new Vector3(0f, 0f, 14f);
                var knightBody = knight.GetComponent<CharacterController>();
                if (knightBody != null) knightBody.enabled = false; // si no, el CharacterController deshace el cambio de posición
                knight.transform.position = across;
                if (knightBody != null) knightBody.enabled = true;
                yield return new WaitForSeconds(3f);
                Check(stillBard.transform.position.z < wall.transform.position.z, "el teletransporte es el último recurso: a los 3 s la bardo sigue en su lado del muro");
                yield return new WaitForSeconds(10f); // a la vista de la cámara espera hasta 8 s; fuera de ella, 4 s
                float bardGap = Flat(stillBard.transform.position, knight.transform.position);
                Check(bardGap < 8f && stillBard.transform.position.z > wall.transform.position.z + 0.5f,
                    $"la bardo no se queda atascada sin camino: llega junto al caballero ({bardGap:0.0} m; bardo z={stillBard.transform.position.z:0.0}, caballero z={knight.transform.position.z:0.0}, muro z={wall.transform.position.z:0.0}, estado {stillBard.GetComponent<CompanionBrain>().State})");
                if (stillBrasa != null)
                {
                    float brasaGap = Flat(stillBrasa.transform.position, knight.transform.position);
                    Check(brasaGap < 9f && stillBrasa.transform.position.z > wall.transform.position.z + 0.5f,
                        $"Brasa no se queda atascada sin camino: llega junto al caballero ({brasaGap:0.0} m; Brasa z={stillBrasa.transform.position.z:0.0}, caballero z={knight.transform.position.z:0.0}, muro z={wall.transform.position.z:0.0}, estado {stillBrasa.Brain.State}, pausada={stillBrasa.Brain.Paused}, caída={stillBrasa.Brain.IsDown})");
                }

                Destroy(wall);
                if (knightBody != null) knightBody.enabled = false;
                knight.transform.position = start;
                if (knightBody != null) knightBody.enabled = true;
                yield return new WaitForSeconds(3f);
            }

            // Brasa: Chispa, Bola (casteo y lanzamiento) y Cortina.
            BrasaAI brasaAi = null;
            BrasaCompanion brasa = null;
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>()) if (b.gameObject.scene.IsValid()) brasa = b;
            if (brasa != null)
            {
                brasa.gameObject.SetActive(true);
                brasa.Brain.Revive(brasa.transform.position); // las pruebas anteriores la dejaron caída
                brasaAi = brasa.GetComponent<BrasaAI>();
                if (brasaAi != null) brasaAi.enabled = false;
                var caster = brasa.GetComponent<CompanionAbilityCaster>();
                Animator anim = brasa.GetComponentInChildren<Animator>();
                Check(anim != null && anim.runtimeAnimatorController != null && anim.runtimeAnimatorController.name == "Brasa", "Brasa lleva el controller de Kevin");
                Vector3 aim = brasa.transform.position + brasa.transform.forward * 6f;
                for (int slot = 0; slot < 3; slot++)
                {
                    caster.ResetCooldowns();
                    yield return null;
                    string[] states = { "Spark", "FireballCast", "CurtainCast" };
                    string[] names = { "la Chispa", "la Bola de fuego", "la Cortina de fuego" };
                    Check(caster.TryUse(slot, aim), $"{names[slot]} empieza");
                    yield return ExpectState(anim, states[slot], 1.0f, "Brasa · " + names[slot]);
                    if (slot == 1) yield return ExpectState(anim, "FireballThrow", 3.5f, "Brasa · la Bola de fuego lanza");
                    yield return new WaitForSeconds(2.5f);
                }
            }

            // Gromm: Temblor y Muro de roca.
            GrommCompanion gromm = null;
            foreach (var g in Resources.FindObjectsOfTypeAll<GrommCompanion>()) if (g.gameObject.scene.IsValid()) gromm = g;
            if (gromm != null)
            {
                gromm.gameObject.SetActive(true);
                gromm.Revive(gromm.transform.position); // las pruebas anteriores lo dejaron caído
                var caster = gromm.GetComponent<CompanionAbilityCaster>();
                Animator anim = gromm.GetComponentInChildren<Animator>();
                Check(anim != null && anim.runtimeAnimatorController != null && anim.runtimeAnimatorController.name == "Gromm", "Gromm lleva el controller de Kevin");
                for (int slot = 0; slot < 2; slot++)
                {
                    caster.ResetCooldowns();
                    yield return null;
                    CompanionAbility ability = caster.GetAbility(slot);
                    if (ability == null) continue;
                    string state = ability is QuakeAbility ? "Quake" : "RockWall";
                    Check(caster.TryUse(slot, gromm.transform.position + gromm.transform.forward * 4f), $"{state} empieza");
                    yield return ExpectState(anim, state, 1.0f, "Gromm · " + state);
                    yield return new WaitForSeconds(3f);
                }
            }

            // Bruto: Mazazo y Arremetida.
            GameObject bruteGo = SpawnPrefab("Assets/_Project/Prefabs/Enemies/Bruto.prefab", around + new Vector3(5f, 0f, 0f));
            var brute = bruteGo.GetComponent<BruteAttack>();
            brute.AutoAttack = false;
            Animator bruteAnim = bruteGo.GetComponentInChildren<Animator>();
            Check(bruteAnim != null && bruteAnim.runtimeAnimatorController != null && bruteAnim.runtimeAnimatorController.name == "Bruto", "el Bruto lleva el controller de Kevin");
            Check(CharacterMeshes(bruteGo) == 1, $"el Bruto dibuja un solo cuerpo ({CharacterMeshes(bruteGo)} mallas de personaje activas)");
            yield return InheritedModelChecks(bruteGo, "Bruto");
            brute.DebugForce(BruteAction.Smash, knightHealth);
            yield return ExpectState(bruteAnim, "Attack", 1.0f, "Bruto · Mazazo");
            yield return new WaitForSeconds(3f);
            brute.DebugForce(BruteAction.Charge, knightHealth);
            yield return ExpectState(bruteAnim, "ChargeWindup", 1.0f, "Bruto · Arremetida");
            yield return new WaitForSeconds(4f);

            // Arquero: tiro apuntado y Lluvia.
            GameObject archerGo = SpawnPrefab("Assets/_Project/Prefabs/Enemies/Arquero.prefab", around + new Vector3(-6f, 0f, 0f));
            var archer = archerGo.GetComponent<ArcherAttack>();
            archer.AutoAttack = false;
            Animator archerAnim = archerGo.GetComponentInChildren<Animator>();
            Check(archerAnim != null && archerAnim.runtimeAnimatorController != null && archerAnim.runtimeAnimatorController.name == "Arquero", "el Arquero lleva el controller de Kevin");
            Check(CharacterMeshes(archerGo) == 1, $"el Arquero dibuja un solo cuerpo ({CharacterMeshes(archerGo)} mallas de personaje activas)");
            yield return InheritedModelChecks(archerGo, "Arquero");
            archer.DebugForce(ArcherAction.Aim, knightHealth);
            yield return ExpectState(archerAnim, "Attack", 1.0f, "Arquero · tiro apuntado");
            yield return new WaitForSeconds(2.5f);
            archer.DebugForce(ArcherAction.Rain, knightHealth);
            yield return ExpectState(archerAnim, "SkyShot", 1.0f, "Arquero · Lluvia");
            yield return new WaitForSeconds(3f);

            // Varkas: Barrido, Lanzada (aviso, embestida y clavado), Silencio y Salto.
            Varkas varkas = SpawnVarkas(around + new Vector3(0f, 0f, 7f));
            Animator varkasAnim = varkas.GetComponentInChildren<Animator>();
            Check(varkasAnim != null && varkasAnim.runtimeAnimatorController != null && varkasAnim.runtimeAnimatorController.name == "Varkas", "Varkas lleva el controller de Kevin");
            Check(CharacterMeshes(varkas.gameObject) == 2, $"Varkas dibuja un solo cuerpo, con su capa ({CharacterMeshes(varkas.gameObject)} mallas: Varkas y la capa)");
            yield return InheritedModelChecks(varkas.gameObject, "Varkas");
            varkas.DebugForceAttack(VarkasAttack.Sweep, knightHealth);
            yield return ExpectState(varkasAnim, "Attack", 1.0f, "Varkas · Barrido");
            yield return new WaitForSeconds(3f);
            varkas.DebugForceAttack(VarkasAttack.Lance, knightHealth);
            yield return ExpectState(varkasAnim, "LungeWindup", 1.0f, "Varkas · Lanzada (aviso)");
            yield return ExpectState(varkasAnim, "Stuck", 4.0f, "Varkas · Lanzada (clavado)");
            yield return new WaitForSeconds(3.5f);
            varkas.DebugForceAttack(VarkasAttack.Silence, knightHealth);
            yield return ExpectState(varkasAnim, "Silence", 1.0f, "Varkas · Orden de silencio");
            yield return new WaitForSeconds(3f);
            varkas.DebugForceAttack(VarkasAttack.Leap, knightHealth);
            yield return ExpectState(varkasAnim, "Leap", 1.0f, "Varkas · Salto");
            yield return new WaitForSeconds(3f);

            KillAllEnemies();
            Destroy(bruteGo);
            Destroy(archerGo);
            if (varkas != null) Destroy(varkas.gameObject);
            if (brasaAi != null) brasaAi.enabled = true; // Brasa estuvo apagada para que no le pegara a los enemigos de prueba
        }

        private Varkas SpawnVarkas(Vector3 at)
        {
            var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Enemies/Teniente.prefab");
            GameObject go = Instantiate(prefab, at, Quaternion.identity);
            EnemySoldier soldier = go.GetComponent<EnemySoldier>();
            soldier.ResetForSpawn(at, Quaternion.identity);
            Varkas v = go.GetComponent<Varkas>();
            v.AutoAttack = false; // las pruebas lanzan cada ataque a mano
            return v;
        }

        private static int ActiveTelegraphs()
        {
            int n = 0;
            foreach (var t in FindObjectsByType<TelegraphShape>(FindObjectsSortMode.None)) if (t.IsActive) n++;
            return n;
        }

        // Varkas (tarea 57): ataques con aviso, clavado, cambio de fase, silencio con y sin muro, salto, aturdimiento y caída.
        private IEnumerator VarkasTests()
        {
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            CompanionBrain mage = null;
            foreach (CompanionBrain other in CompanionBrain.All) if (other.name == "Aprendiz") mage = other;
            foreach (var g in FindObjectsByType<GrommCompanion>(FindObjectsSortMode.None)) g.enabled = false;
            foreach (var ai in FindObjectsByType<BardCombatAI>(FindObjectsSortMode.None)) ai.AutoCast = false;
            var song = bard.GetComponent<SongBuff>();
            // Las pruebas anteriores dejan a los héroes heridos: si Lira cae en la Lanzada, ya no puede cantar para el resto de la prueba.
            bard.Health.Heal(bard.Health.MaxHealth);
            knight.GetComponent<Health>().Heal(knight.GetComponent<Health>().MaxHealth);
            if (mage != null) mage.Health.Heal(mage.Health.MaxHealth);

            // Todos quietos para que cada ataque tenga un blanco que no se mueva.
            bard.AddMoveLock();
            if (mage != null) mage.AddMoveLock();

            Varkas varkas = SpawnVarkas(knight.transform.position + new Vector3(3f, 0f, 0f));
            Check(varkas != null && varkas.Health.MaxHealth >= 1499f, $"el Teniente lleva Varkas con {varkas.Health.MaxHealth:0} de vida");
            yield return null;

            // --- Barrido: aviso y daño.
            song.Interrupt(); // con la canción el caballero esquiva el 25 % de los golpes: así el daño medido es seguro
            float kHp = knight.GetComponent<Health>().CurrentHealth;
            varkas.transform.position = knight.transform.position + new Vector3(2.5f, 0f, 0f);
            varkas.DebugForceAttack(VarkasAttack.Sweep, knight.GetComponent<Health>());
            yield return new WaitForSeconds(0.4f);
            Check((ActiveTelegraphs() >= 1 || GroundWarnings.Any()) && varkas.CurrentAttack == VarkasAttack.Sweep, "el Barrido muestra su aviso en el suelo");
            yield return new WaitForSeconds(1.2f);
            Check(knight.GetComponent<Health>().CurrentHealth <= kHp - 15f, $"el Barrido le hace daño al caballero ({kHp:0} a {knight.GetComponent<Health>().CurrentHealth:0})");
            Check(ActiveTelegraphs() == 0 && !GroundWarnings.Any() && !varkas.IsAttacking, "el aviso se apaga al terminar");
            yield return new WaitForSeconds(0.8f);

            // --- Lanzada: línea hacia Lira, y queda clavado.
            float bHp = bard.Health.CurrentHealth;
            Vector3 lineDir = Vector3.right;
            varkas.transform.position = bard.transform.position - lineDir * 6f;
            varkas.GetComponent<NavMeshAgent>().Warp(varkas.transform.position);
            varkas.DebugForceAttack(VarkasAttack.Lance);
            yield return new WaitForSeconds(1.3f);
            Check(bard.Health.CurrentHealth <= bHp - 15f, $"la Lanzada le hace daño a Lira ({bHp:0} a {bard.Health.CurrentHealth:0})");
            Check(varkas.IsStuck, "después de la Lanzada queda clavado");
            float vHp = varkas.Health.CurrentHealth;
            varkas.Health.TakeDamage(DamageInfo.Create(10f, null, Team.Heroes, varkas.transform.position, Vector3.zero));
            float loss = vHp - varkas.Health.CurrentHealth;
            Check(Mathf.Abs(loss - 15f) < 0.5f, $"clavado recibe un 50 % más de daño (10 de golpe, perdió {loss:0.0})");
            yield return new WaitForSeconds(1.5f);
            Check(!varkas.IsStuck, "el clavado dura 1,5 s");
            vHp = varkas.Health.CurrentHealth;
            varkas.Health.TakeDamage(DamageInfo.Create(10f, null, Team.Heroes, varkas.transform.position, Vector3.zero));
            Check(Mathf.Abs(vHp - varkas.Health.CurrentHealth - 10f) < 0.5f, "y luego recibe el daño normal");
            yield return new WaitForSeconds(0.8f);

            // --- Cambio de fase a media vida.
            int phaseEvents = 0;
            varkas.PhaseChanged += _ => phaseEvents++;
            Check(varkas.Phase == 1, "empieza en la fase 1");
            float toHalf = varkas.Health.CurrentHealth - varkas.Health.MaxHealth * 0.49f;
            varkas.Health.TakeDamage(DamageInfo.Create(toHalf, null, Team.Heroes, varkas.transform.position, Vector3.zero));
            Check(varkas.Phase == 2 && phaseEvents == 1, "a media vida pasa a la fase 2 y avisa");

            // --- Orden de silencio: corta la canción y los hechizos, y Lira calla 6 s.
            song.ResetSong();
            varkas.transform.position = bard.transform.position + new Vector3(0f, 0f, 5f);
            varkas.GetComponent<NavMeshAgent>().Warp(varkas.transform.position);
            if (mage != null) mage.GetComponent<CompanionAbilityCaster>().TryUse(0, varkas.transform.position);
            Check(song.IsSinging, "Lira canta antes de la orden");
            varkas.DebugForceAttack(VarkasAttack.Silence);
            yield return new WaitForSeconds(0.8f);
            Check(ActiveTelegraphs() >= 1 || GroundWarnings.Any(), "la Orden de silencio muestra el anillo que crece");
            yield return new WaitForSeconds(1.3f);
            Check(song.IsSilenced && !song.IsSinging, "la Orden de silencio corta la canción de Lira");
            if (mage != null) Check(!mage.GetComponent<CompanionAbilityCaster>().IsCasting, "y corta el casteo de los hechizos");
            yield return new WaitForSeconds(4.5f);
            Check(!song.IsSinging && song.IsSilenced, "Lira sigue sin cantar 4,5 s después (el corte normal ya habría pasado)");
            yield return new WaitForSeconds(2f);
            Check(song.IsSinging && !song.IsSilenced, "pasados 6 s vuelve a cantar");

            // --- El Muro de roca de Gromm bloquea la Orden de silencio.
            song.ResetSong();
            Vector3 mid = (varkas.transform.position + bard.transform.position) * 0.5f;
            RockWall.Raise(mid, bard.transform.position - varkas.transform.position, 5f, 2f, 0.8f, 6f, 0.1f, 0.5f, null);
            yield return new WaitForSeconds(0.5f);
            varkas.DebugForceAttack(VarkasAttack.Silence);
            yield return new WaitForSeconds(2.3f);
            Check(song.IsSinging && !song.IsSilenced, "con un Muro de roca de por medio, Lira sigue cantando");
            yield return new WaitForSeconds(0.8f);

            // --- Salto: círculo sobre Lira o Brasa y daño al caer.
            Health jumpTarget = mage != null ? mage.Health : bard.Health;
            Transform jumpTransform = jumpTarget.transform;
            Vector3 markedPoint = jumpTransform.position;
            varkas.transform.position = jumpTransform.position + new Vector3(0f, 0f, -7f);
            varkas.GetComponent<NavMeshAgent>().Warp(varkas.transform.position);
            float jHp = jumpTarget.CurrentHealth;
            varkas.DebugForceAttack(VarkasAttack.Leap, jumpTarget); // el blanco lo elige la prueba: si no, salta sobre el más cercano (Lira o el Aprendiz)
            yield return new WaitForSeconds(0.5f);
            Check(ActiveTelegraphs() >= 1 || GroundWarnings.Any(), "el Salto marca el círculo donde va a caer");
            yield return new WaitForSeconds(1.8f);
            Check(jumpTarget.CurrentHealth <= jHp - 18f, $"el Salto le hace daño a quien estaba marcado ({jHp:0} a {jumpTarget.CurrentHealth:0})");
            Check(Flat(varkas.transform.position, markedPoint) < 2.5f, $"y Varkas cae sobre el punto marcado ({Flat(varkas.transform.position, markedPoint):0.0} m del punto; el blanco quedó a {Flat(jumpTransform.position, markedPoint):0.0} m)");
            yield return new WaitForSeconds(0.8f);

            // --- Un aturdimiento (el Temblor de Gromm) cancela el ataque.
            kHp = knight.GetComponent<Health>().CurrentHealth;
            varkas.transform.position = knight.transform.position + new Vector3(2.5f, 0f, 0f);
            varkas.GetComponent<NavMeshAgent>().Warp(varkas.transform.position);
            varkas.DebugForceAttack(VarkasAttack.Sweep, knight.GetComponent<Health>());
            yield return new WaitForSeconds(0.3f);
            varkas.GetComponent<StatusEffects>().Stun(1.5f);
            yield return new WaitForSeconds(0.7f); // la animación sale del ataque con una reacción al golpe y el aviso de Kevin se desvanece
            Check(!varkas.IsAttacking && ActiveTelegraphs() == 0 && !GroundWarnings.Any(), "aturdir a Varkas cancela el ataque y su aviso");
            yield return new WaitForSeconds(1.5f);
            Check(knight.GetComponent<Health>().CurrentHealth >= kHp - 0.1f, "el ataque cancelado no hace daño");

            // --- Caída.
            bool defeated = false;
            varkas.Defeated += _ => defeated = true;
            varkas.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Heroes, varkas.transform.position, Vector3.zero));
            Check(defeated, "Varkas avisa al caer (Defeated)");

            bard.RemoveMoveLock();
            if (mage != null) mage.RemoveMoveLock();
        }

        private static UnityEngine.UI.Text FindText(string name, string parentName = null)
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Text>())
            {
                if (!t.gameObject.scene.IsValid() || t.gameObject.name != name) continue;
                if (parentName != null && (t.transform.parent == null || t.transform.parent.name != parentName)) continue;
                return t;
            }

            return null;
        }

        // El HUD de la interfaz nueva (#117) cuelga cada pieza de «Marco_<NOMBRE>»: se busca por algún ancestro, no solo por el padre.
        private static Transform FindUnder(string ancestorName, string name)
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (!t.gameObject.scene.IsValid() || t.name != name) continue;
                for (Transform up = t.parent; up != null; up = up.parent) if (up.name == ancestorName) return t;
            }

            return null;
        }

        private static int CountUnder(string ancestorName, string namePrefix)
        {
            int n = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
            {
                if (!t.gameObject.scene.IsValid() || !t.name.StartsWith(namePrefix)) continue;
                for (Transform up = t.parent; up != null; up = up.parent) if (up.name == ancestorName) { n++; break; }
            }

            return n;
        }

        private static bool CrossShown()
        {
            Transform cross = FindUnder("Marco_BARDO", "CruzA");
            var image = cross != null ? cross.GetComponent<UnityEngine.UI.Image>() : null;
            return image != null && image.enabled;
        }

        private static int CountNamed(string name, string parentName)
        {
            int n = 0;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.gameObject.scene.IsValid() && t.name == name && t.parent != null && t.parent.name == parentName && t.gameObject.activeInHierarchy) n++;
            return n;
        }

        // Interfaz de la fase 2 (tarea 64): panel del grupo, barra de Varkas y el ícono de la canción silenciada.
        private IEnumerator HudTests()
        {
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            var song = bard.GetComponent<SongBuff>();
            bard.Health.Heal(bard.Health.MaxHealth);
            Check(FindObjectsByType<TheLastBeat.UI.PartyHud>(FindObjectsSortMode.None).Length == 1, "el HUD tiene PartyHud (prefab)");

            // Brasa vuelve a la escena (en el modo completo ya está, caída).
            BrasaCompanion brasa = null;
            foreach (var b in Resources.FindObjectsOfTypeAll<BrasaCompanion>()) if (b.gameObject.scene.IsValid()) brasa = b;
            if (brasa != null && !brasa.gameObject.activeSelf) brasa.gameObject.SetActive(true);
            yield return new WaitForSeconds(1.5f);

            // --- Panel del grupo: una fila por compañero, con las recargas de sus habilidades (HUD de #117: «Marco_<NOMBRE>»).
            int rowsShown = CountUnder("PartyCanvas", "Marco_");
            Check(rowsShown >= 3, $"el panel del grupo muestra a la bardo, a Brasa y a Gromm ({rowsShown} filas)");
            Check(FindUnder("Marco_BARDO", "Habilidad2") != null, "el HUD muestra las 2 habilidades de la bardo");
            Check(FindUnder("Marco_BRASA", "Habilidad1") != null && FindUnder("Marco_GROMM", "Habilidad1") != null, "y las habilidades de Brasa y de Gromm");
            var downLabel = FindText("FueraDeCombate");
            if (brasa != null && !brasa.IsDown)
            {
                brasa.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Demons, brasa.transform.position, Vector3.zero));
                yield return new WaitForSeconds(0.5f);
            }

            bool anyDown = false;
            foreach (var t in Resources.FindObjectsOfTypeAll<UnityEngine.UI.Text>())
                if (t.gameObject.scene.IsValid() && t.gameObject.name == "FueraDeCombate" && t.gameObject.activeInHierarchy) anyDown = true;
            Check(anyDown, "un compañero caído se muestra «FUERA DE COMBATE»");

            // --- Barra de jefe de Varkas.
            Check(CountNamed("BarraDeJefe", "PartyCanvas") == 0, "sin Varkas no hay barra de jefe");
            Varkas varkas = SpawnVarkas(knight.transform.position + new Vector3(6f, 0f, 0f));
            yield return new WaitForSeconds(0.6f);
            Check(CountNamed("BarraDeJefe", "PartyCanvas") == 1, "con Varkas en la escena aparece la barra de jefe");
            var phase = FindText("Fase", "BarraDeJefe");
            Check(phase != null && phase.text == string.Empty, "empieza sin aviso de fase");
            float toHalf = varkas.Health.CurrentHealth - varkas.Health.MaxHealth * 0.49f;
            varkas.Health.TakeDamage(DamageInfo.Create(toHalf, null, Team.Heroes, varkas.transform.position, Vector3.zero));
            yield return new WaitForSeconds(0.5f);
            Check(phase != null && phase.text == "FASE 2", "al cambiar de fase la barra dice FASE 2");
            varkas.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Heroes, varkas.transform.position, Vector3.zero));
            yield return new WaitForSeconds(3.2f);
            Check(CountNamed("BarraDeJefe", "PartyCanvas") == 0, "al caer Varkas la barra desaparece");

            // --- El ícono de la canción cuando la silencian.
            song.ResetSong();
            yield return new WaitForSeconds(0.3f);
            Check(!CrossShown(), "con Lira cantando la insignia de la canción no lleva la cruz");
            song.Silence(6f);
            yield return new WaitForSeconds(0.5f);
            Check(CrossShown(), "silenciada, la insignia de la canción muestra la cruz");
            song.ResetSong();
            yield return new WaitForSeconds(0.5f);
            Check(!CrossShown(), "al volver a cantar la cruz desaparece");
        }

        // La bardo sobre la IA de compañeros (tarea 52): seguir, refugiarse detrás de Gromm, caer y revivir.
        private IEnumerator BardTests()
        {
            KillAllEnemies();
            yield return new WaitForSeconds(1.2f);

            PlayerController knight = FindFirstObjectByType<PlayerController>();
            BardCompanion bard = FindFirstObjectByType<BardCompanion>();
            GrommCompanion gromm = FindFirstObjectByType<GrommCompanion>();
            CompanionBrain brain = bard.Brain;
            bard.Health.Heal(bard.Health.MaxHealth);

            Check(brain != null && brain.Role != null && brain.Role.behavior == CompanionRole.Behavior.Support && brain.Role.lossIsDefeat,
                  "la bardo se mueve con el CompanionBrain del rol de apoyo y perderla es derrota");
            Check(brain.Role.seeksShelter, "el rol de apoyo busca refugio detrás de Gromm");

            // --- Sigue al caballero cuando se aleja.
            var controller = knight.GetComponent<CharacterController>();
            controller.enabled = false;
            knight.transform.position += new Vector3(7f, 0f, 0f);
            controller.enabled = true;
            yield return new WaitForSeconds(4f);
            float dist = Flat(bard.transform.position, knight.transform.position);
            Check(dist <= brain.Role.followDistance + brain.Role.tolerance + 2f, $"la bardo sigue al caballero cuando se aleja ({dist:0.0} m)");
            Check(bard.State == BardCompanion.CompanionState.Following, "y está en estado Following");

            // --- Se refugia detrás de Gromm cuando un enemigo se le acerca.
            if (gromm != null)
            {
                Vector3 away = (bard.transform.position - gromm.transform.position).normalized;
                EnemySoldier threat = Spawn(bard.transform.position + away * 3.5f);
                threat.Health.SetMaxHealth(100000f, true);
                bool fled = false;
                for (int i = 0; i < 10; i++)
                {
                    threat.Stun(4f);
                    yield return new WaitForSeconds(0.5f);
                    fled |= bard.State == BardCompanion.CompanionState.Fleeing;
                }

                float bardToThreat = Flat(bard.transform.position, threat.transform.position);
                float grommToThreat = Flat(gromm.transform.position, threat.transform.position);
                Check(fled, "ante el enemigo la bardo entra en estado Fleeing");
                Check(bardToThreat >= grommToThreat - 0.3f, $"y queda detrás de Gromm (bardo a {bardToThreat:0.0} m del enemigo, Gromm a {grommToThreat:0.0} m)");
                KillAllEnemies();
                yield return new WaitForSeconds(1.5f);
            }

            // --- Cae: derrota, una sola vez.
            int died = 0, states = 0;
            bard.Died += () => died++;
            bard.StateChanged += _ => states++;
            bard.Health.TakeDamage(DamageInfo.Create(99999f, null, Team.Demons, bard.transform.position, Vector3.zero));
            Check(died == 1 && bard.IsDead && bard.State == BardCompanion.CompanionState.Dead, "la bardo cae: avisa una vez (Died) y queda en Dead");
            Check(states >= 1, "y avisa del cambio de estado (StateChanged)");

            // --- Revive: vida llena, siguiendo y cantando.
            bard.Revive(knight.transform.position + new Vector3(-2f, 0f, -2f));
            yield return new WaitForSeconds(2f);
            Check(!bard.IsDead && bard.State != BardCompanion.CompanionState.Dead, "al revivir deja de estar caída");
            Check(Mathf.Approximately(bard.Health.CurrentHealth, bard.Health.MaxHealth), "con la vida llena");
            Check(bard.GetComponent<SongBuff>().IsSinging, "y cantando");
            Check(Flat(bard.transform.position, knight.transform.position) < 7f, "y junto al caballero");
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
            KillAllEnemies(); // un soldado suelto que le pegue a Lira cortaría la canción por otra causa
            yield return new WaitForSeconds(0.3f);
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
