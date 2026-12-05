# Balance de la pelea contra Varkas (tarea #67)

Simulación del jefe del nivel 1 para ajustar los valores antes de las pruebas con personas. Es un modelo simple: sirve para comparar configuraciones y encontrar extremos,
**no sustituye a las pruebas con personas** que pide #67 (cada integrante trae a alguien).

## Cómo funciona

`Fase2TestSetup.RunBalance` (con pantalla): en `Test_Fase2`, el grupo completo (Aldren 200 de vida, Lira, Brasa 90 y Gromm 400) contra Varkas solo, repetido varias veces con tres comportamientos del caballero,
y el resultado en `Logs/fase2_balance.md`:

| Modo | Qué hace el caballero |
|---|---|
| **Pasivo** | Nada. Mide cuánto logra la IA sola («la IA aliada ayuda sin jugar sola») |
| **Ataca** | Va hacia Varkas y le pega (combo y Giro), sin mirar sus avisos |
| **Esquiva** | Igual, pero sale del área de cada aviso (se aleja del Barrido, se aparta de la línea de la Lanzada). Es un esquivador torpe: una persona que aprende los avisos lo hace mejor |

Pierde el grupo si cae el caballero o Lira (regla de #42); 90 s sin ganar nadie es «tiempo agotado». Las peleas van al doble de velocidad.
Variables: `BAL_RUNS` (peleas por modo) y `BAL_VARIANT="hp=1500,intervalo=2,lanzada=18,salto=22,barrido=16,lira=110"` para probar valores sin tocar los assets.

```bash
BAL_RUNS=8 DISPLAY=:0 Unity -batchmode -projectPath . -executeMethod TheLastBeat.EditorTools.Fase2TestSetup.RunBalance
```

## Qué se encontró con los valores de partida (10 peleas por modo)

- **Lira es el punto débil:** el grupo perdió siempre porque cayó Lira, **nunca** el caballero (0 caídas en 30 peleas). Tres de los cuatro ataques de Varkas la buscan (la Lanzada va hacia ella, el Salto cae sobre ella o Brasa, y la prioriza al perseguir).
- **La pelea era corta:** unos 18 s con Varkas de 600 de vida.
- Pasivo: 0 de 10 victorias (Lira cae en unos 20 s). Ataca: 5 de 10. Esquiva: 1 de 10.

## Configuraciones probadas (8 peleas por modo; la primera, 10)

| Configuración | Pasivo gana | Ataca gana | Esquiva gana | Duración |
|---|---|---|---|---|
| Valores de partida (600 de vida, ataques cada 1,2 s, Barrido 20 / Lanzada 25 / Salto 30, Lira 80) | 0 de 10 | 5 de 10 | 1 de 10 | 18 s |
| V2: 1.000 de vida y ataques cada 2 s | 0 de 8 | 4 de 8 | 2 de 8 | 29 s |
| V3: V2 y daños 16 / 18 / 22 | 0 de 8 | 8 de 8 | 5 de 8 | 29 s |
| V4: V3 y Lira con 110 de vida | 0 de 8 | 8 de 8 | 7 de 8 | 33 s |
| **V5: V4 con Varkas de 1.500 de vida** (la elegida) | 0 de 8 | 6 de 8 | 3 de 8 | 45 s |

**Elegida: V5**, por la duración de unos 45 s (un jefe de un nivel de 10 a 15 minutos), porque el grupo solo nunca gana, y porque quien ataca gana 6 de cada 8 sin mirar los avisos;
una persona que además aprenda los avisos debería ganar más. V4 (1.000 de vida) es la opción más fácil si en las pruebas con personas resulta demasiado dura.

**Comprobación con los valores ya aplicados en los prefabs** (8 peleas por modo): Pasivo 0 de 8, Ataca 5 de 8, Esquiva 3 de 8, duración de unos 47 s; la IA sola nunca gana.

## Valores aplicados

| Qué | Antes | Ahora | Dónde |
|---|---|---|---|
| Vida de Varkas | 600 | **1.500** | `Teniente.prefab` (menú *Fase 2 > 6*) |
| Pausa entre ataques de Varkas | 1,2 s | **2 s** | `Varkas.attackInterval` |
| Barrido / Lanzada / Salto | 20 / 25 / 30 | **16 / 18 / 22** | `Varkas.sweepDamage`, `lanceDamage`, `leapDamage` |
| Vida de Lira | 80 | **110** | `Bardo.prefab` (menú *Fase 2 > 9*) |

Todos se cambian en los campos del Inspector (o con esos menús) sin tocar código.

## Qué mirar en las pruebas con personas (#67)

1. ¿La pelea dura entre 40 y 60 s? ¿Se siente corta o eterna?
2. ¿Se entiende cada aviso (media luna, línea, anillo, círculo) sin que nadie lo explique?
3. ¿Lira cae demasiado pronto? Si sí: más vida (`Bardo.prefab`) o menos daño en la Lanzada y el Salto. Si sobra: bajar su vida a 90 o 100.
4. ¿La Orden de silencio (fase 2) se siente injusta con el Muro de roca de Gromm? Debería poder evitarse.
5. ¿Gromm y Brasa hacen lo que se espera sin que el jugador los maneje?

Otras ideas si hace falta más margen: que el Salto prefiera a Brasa cuando Lira acaba de recibir daño, o que la Lanzada solo apunte a Lira si está a más de 3,5 m (ya es así) y a menos de 8 m.
