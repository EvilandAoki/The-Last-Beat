"""
Efectos de sonido básicos de The Last Beat (tarea 31). Genera, en Assets/_Project/Audio/SFX/, WAV mono a 48 kHz:

  Combo_Ataque_Debil_01..03   Combo_Ataque_Fuerte_01..03   barrido del arma al empezar cada golpe
  Impacto_Debil_01..03        Impacto_Fuerte_01..03        golpe que conecta con un enemigo
  Giro_01..02                 Explosion_01..02             habilidad Giro (1,4 s, 3 vueltas) y su explosión final
  Embestida_01..02                                         habilidad Embestida (0,7 s)
  Dano_Recibido_01..03                                     el caballero recibe daño
  Soldado_Muerte_01..02                                    muere un demonio soldado
  Cancion_Interrumpida_01..02                              golpean a la bardo y su canción se corta

Tarea 62 (enemigos nuevos, elementos, voces e interfaz; semilla propia, no cambia los de arriba):
  Bruto_Aviso/Golpe_01..02, Bruto_Muerte_01            el bruto: gruñido que sube antes del golpe al suelo
  Teniente_Aviso/Golpe_01..02, Teniente_Grito_01, Teniente_Muerte_01   espada que se desenvaina y rugido del jefe
  Fuego_Aviso/Bola/Impacto_01..02                      la bruja: llama que se carga, bola y estallido
  Tierra_Aviso/Golpe_01..02                            el suelo que retumba y se parte
  Flecha_Aviso/Disparo/Impacto_01..02                  el arquero: arco que se tensa, disparo y flecha que se clava
  Demonio_Grunido_01..03                               voces de los demonios al aparecer
  UI_Dialogo_01..02, UI_Objetivo_01, UI_Volver_01      pasar diálogo, checkpoint del minimapa y volver en menús

Sintetizados desde cero (sin samples). Cada categoría queda a un volumen de referencia común y con pico
máximo en -1 dBFS. Uso:  python Tools/Audio/sfx.py [carpeta_de_salida]
"""
import os
import sys

import numpy as np

from chiptune import (SR, db, decae, eco, entrada_suave, filtro_variable, guardar, pasa_altos, pasa_banda, pasa_bajos,
                      pico, pulso, reducir_bits, rms_max, saturar, seno, sierra, triangulo)

# Volumen de referencia por categoría: RMS máximo en ventanas de 50 ms (dBFS).
NIVEL = {"Combo_Ataque_Debil": -17, "Combo_Ataque_Fuerte": -15, "Impacto_Debil": -12, "Impacto_Fuerte": -10,
         "Giro": -16, "Explosion": -9, "Embestida": -14, "Dano_Recibido": -12, "Soldado_Muerte": -13,
         "Cancion_Interrumpida": -13,
         # tarea 62: los avisos un poco por encima del combate, para que se oigan antes del golpe
         "Bruto_Aviso": -12, "Bruto_Golpe": -10, "Bruto_Muerte": -13, "Teniente_Aviso": -12, "Teniente_Golpe": -11,
         "Teniente_Grito": -11, "Teniente_Muerte": -12, "Fuego_Aviso": -13, "Fuego_Bola": -13, "Fuego_Impacto": -10,
         "Tierra_Aviso": -13, "Tierra_Golpe": -10, "Flecha_Aviso": -15, "Flecha_Disparo": -14, "Flecha_Impacto": -13,
         "Demonio_Grunido": -16, "UI_Dialogo": -20, "UI_Objetivo": -17, "UI_Volver": -19}


def n_de(s):
    return int(s * SR)


def curva(n, ini, fin, forma=1.0):
    """Valor que va de ini a fin a lo largo de n muestras (forma > 1 = cambia más al final)."""
    return ini + (fin - ini) * np.linspace(0, 1, n) ** forma


def campana(n, pico_rel, subida=2.0, bajada=2.0):
    """Envolvente que sube hasta pico_rel (0..1 de la duración) y baja: el paso del arma."""
    t = np.linspace(0, 1, n)
    e = np.where(t < pico_rel, (t / pico_rel) ** subida, ((1 - t) / (1 - pico_rel)) ** bajada)
    return e


# ------------------------------------------------------------------------------------------- golpes del combo
def barrido(rng, fuerte, variante):
    dur = rng.uniform(0.34, 0.42) if fuerte else rng.uniform(0.2, 0.26)
    n = n_de(dur)
    ruido = rng.uniform(-1, 1, n)
    lo, hi = (380, 1500) if fuerte else (700, 3200)
    centro = np.concatenate([curva(n // 2, lo, hi * rng.uniform(0.9, 1.1), 1.5), curva(n - n // 2, hi, lo * 1.2, 0.7)])
    x = filtro_variable(ruido, centro, q=1.6) * campana(n, rng.uniform(0.45, 0.6), 1.6, 2.2)
    if fuerte:
        grave = (85, 110, 70)[variante]
        x += seno(curva(n, grave, grave * 0.7), n) * campana(n, 0.5, 2, 2) * 0.3    # peso del espadón
    return x


def impacto(rng, fuerte, variante):
    """Variante 0: golpe seco. 1: el arma contra la armadura (timbre metálico). 2: crujiente, más 8 bits."""
    n = n_de(0.5 if fuerte else 0.3)
    k = rng.uniform(0.85, 1.2) * (0.85, 1.0, 1.15)[variante]
    golpe = seno(40 * k + (130 if fuerte else 160) * k * decae(n, 0.025), n) * decae(n, 0.11 if fuerte else 0.06)
    chasquido = pasa_altos(rng.uniform(-1, 1, n), 2200) * decae(n, 0.014 if fuerte else 0.008)
    cuerpo = pasa_banda(rng.uniform(-1, 1, n), 350, 1800) * decae(n, 0.05 if fuerte else 0.03)
    x = golpe + chasquido * 0.4 + cuerpo * (0.8 if fuerte else 0.6)
    if variante == 1:
        metal = sum(seno(f * k, n) * decae(n, tau) for f, tau in ((1870, 0.09), (2730, 0.06), (4110, 0.04)))
        x = x * 0.8 + metal * 0.22
    elif variante == 2:
        blip = pulso(curva(n, 1100 * k, 160 * k, 0.5), n, 0.125) * decae(n, 0.04)
        x = x * 0.85 + blip * 0.45 + pasa_banda(rng.uniform(-1, 1, n), 800, 2600) * decae(n, 0.02) * 0.6
    else:
        x = x + pulso(curva(n, 900 * k, 180 * k, 0.5), n, 0.25) * decae(n, 0.025) * 0.2
    return pasa_bajos(saturar(x, 2.8 if fuerte else 2.0), 9000)


# ------------------------------------------------------------------------------------------- habilidades
def giro(rng):
    n = n_de(1.4)
    t = np.arange(n) / SR
    vuelta = 0.5 - 0.5 * np.cos(2 * np.pi * (3 / 1.4) * t + rng.uniform(0, 0.5))   # 3 vueltas en 1,4 s
    centro = 500 + 1900 * vuelta
    x = filtro_variable(rng.uniform(-1, 1, n), centro, q=1.4) * (0.45 + 0.55 * vuelta)
    env = np.clip(t / 0.08, 0, 1) * np.clip((1.4 - t) / 0.15, 0, 1)
    zumbido = pulso(curva(n, 110, 150) * (1 + 0.04 * vuelta), n, 0.125) * 0.06
    return (x + zumbido) * env


def explosion(rng, variante):
    n = n_de(1.5)
    t = np.arange(n) / SR
    base = (45, 36)[variante]
    boom = seno(base + (70, 95)[variante] * decae(n, 0.06), n) * decae(n, (0.28, 0.4)[variante])
    rugido = pasa_bajos(np.cumsum(rng.uniform(-1, 1, n)) / 60, 900) * decae(n, 0.35)  # ruido marrón
    rugido /= max(pico(rugido), 1e-9)
    estallido = pasa_altos(rng.uniform(-1, 1, n), 1500) * decae(n, 0.03)
    chispas = np.zeros(n)
    for i in rng.integers(0, n_de(0.7), 40):
        m = min(n - i, n_de(0.004))
        chispas[i:i + m] += rng.uniform(-1, 1, m) * rng.uniform(0.3, 1) * np.exp(-t[i] / 0.3)
    x = boom * 1.0 + rugido * (0.8, 1.0)[variante] + estallido * 0.5 + pasa_altos(chispas, 2500) * (0.35, 0.15)[variante]
    return pasa_bajos(reducir_bits(saturar(x, 2.2), 8), 8000)


def embestida(rng, variante):
    """Variante 0: carga con pisadas. 1: arranque explosivo y viento más agudo."""
    n = n_de(0.72)
    t = np.arange(n) / SR
    carga = np.clip(t / (0.1, 0.03)[variante], 0, 1) * np.clip((0.72 - t) / 0.3, 0, 1)
    lo, hi = ((250, 1300), (450, 2300))[variante]
    viento = filtro_variable(rng.uniform(-1, 1, n), curva(n, lo, hi * rng.uniform(0.9, 1.1), 0.8), q=1.2)
    retumbo = seno(curva(n, (55, 75)[variante], (95, 60)[variante]), n) * 0.5
    x = (viento + retumbo) * carga
    if variante == 0:
        for k in range(4):                                   # pisadas rápidas de la carga
            i = n_de(0.12 + k * 0.085)
            m = min(n - i, n_de(0.06))
            x[i:i + m] += seno(110, m) * decae(m, 0.015) * 0.6
    else:
        m = n_de(0.25)
        x[:m] += pasa_banda(rng.uniform(-1, 1, m), 120, 900) * decae(m, 0.05) * 0.9   # golpe del arranque
    return saturar(x, 1.6)


# ------------------------------------------------------------------------------------------- daño, muerte y canción
def dano_recibido(rng):
    n = n_de(0.32)
    t = np.arange(n) / SR
    f0 = rng.uniform(620, 820)
    f = curva(n, f0, f0 * 0.32, 0.7) * (1 + 0.05 * np.sin(2 * np.pi * 38 * t))
    quejido = pulso(f, n, 0.5) * decae(n, 0.12) * 0.55
    golpe = seno(curva(n, 140, 60), n) * decae(n, 0.05)
    ruido = pasa_banda(rng.uniform(-1, 1, n), 500, 3000) * decae(n, 0.02) * 0.5
    return saturar(quejido + golpe + ruido, 1.8)


def soldado_muerte(rng):
    n = n_de(0.9)
    t = np.arange(n) / SR
    f = curva(n, rng.uniform(120, 145), 48, 0.6)
    raspado = 1 + 0.5 * np.sin(2 * np.pi * 31 * t)          # garganta áspera
    grunido = pasa_banda(sierra(f, n) * raspado, 250, 1100) * np.clip(t / 0.03, 0, 1) * np.clip((0.7 - t) / 0.4, 0, 1)
    caida = triangulo(curva(n, 420, 90, 0.5), n) * decae(n, 0.18) * 0.25   # arpegio que se apaga, 8 bits
    poof = pasa_banda(rng.uniform(-1, 1, n), 600, 4000) * np.exp(-np.maximum(t - 0.45, 0) / 0.12) * (t > 0.45) * 0.5
    return saturar(grunido * 1.2 + caida + poof, 1.8)


def cancion_interrumpida(rng, variante):
    n = n_de(0.8)
    t = np.arange(n) / SR
    if variante == 0:
        # El acorde del laúd se frena como una cinta (tape stop) y se rompe en ruido.
        frenado = curva(n, 1.0, 0.22, 1.6)
        x = sum(pulso(440 * 2 ** (s / 12) * frenado, n, 0.25) for s in (0, 3, 7)) / 3
        x *= decae(n, 0.35)
    else:
        # Rayón de disco: el tono va y viene rápido y se ahoga.
        vaiven = 1 + 0.45 * np.sin(2 * np.pi * curva(n, 9, 3) * t)
        x = sum(pulso(523 * 2 ** (s / 12) * vaiven * curva(n, 1, 0.5), n, 0.125) for s in (0, 4, 7)) / 3
        x *= decae(n, 0.25)
    cortes = (np.floor(t / 0.045) % 2 == 0) | (t < 0.12)     # tartamudeo digital
    glitch = pasa_altos(rng.uniform(-1, 1, n), 1800) * ((t > 0.08) & (t < 0.35)) * 0.35
    return pasa_bajos(reducir_bits((x * cortes + glitch) * np.clip((0.8 - t) / 0.2, 0, 1), 7), 7000)


# ------------------------------------------------------------------------------------------- tarea 62
def pegar(n, *partes):
    """Suma (inicio en segundos, señal) en un buffer de n muestras."""
    out = np.zeros(n)
    for t0, x in partes:
        i = n_de(t0)
        m = min(len(x), n - i)
        if m > 0:
            out[i:i + m] += x[:m]
    return out


def temblor(rng, n, por_segundo=12):
    """Desvío lento e irregular (-1..1 aprox.): lo que hace que una voz no suene a máquina."""
    k = max(3, int(n / SR * por_segundo) + 2)
    return np.interp(np.arange(n), np.linspace(0, n, k), rng.normal(0, 0.6, k))


def grunido(rng, dur, f0, f1, aspereza=0.6, formante=(250, 900)):
    """Voz de demonio: sierra grave con temblor, filtrada como una garganta, con carraspeo y aire."""
    n = n_de(dur)
    f = curva(n, f0, f1) * 2 ** (0.08 * temblor(rng, n))
    fry = 0.6 + 0.4 * pulso(curva(n, 34, 26), n, 0.3)          # carraspeo (vocal fry)
    x = sierra(f, n) * fry
    voz = pasa_banda(x, *formante) + 0.3 * pasa_banda(x, 1200, 2400)
    aire = pasa_banda(rng.uniform(-1, 1, n), 400, 2500) * 0.35 * aspereza
    return saturar((voz + aire) * campana(n, 0.3, 1.5, 1.2), 2.5)


def granos(rng, n, cuantos, desde, hasta, f_corte=1500):
    """Piedritas o chispas: golpecitos de ruido sueltos entre desde y hasta (segundos)."""
    out = np.zeros(n)
    for _ in range(cuantos):
        m = n_de(rng.uniform(0.008, 0.03))
        i = n_de(rng.uniform(desde, hasta))
        g = pasa_altos(rng.uniform(-1, 1, m), f_corte) * decae(m, 0.006) * rng.uniform(0.3, 1)
        m = min(m, n - i)
        if m > 0:
            out[i:i + m] += g[:m]
    return out


def metal(n, f, tau=0.4):
    """Timbre de espada o armadura: parciales inarmónicos que se apagan a distinto ritmo."""
    return sum(a * seno(f * r, n) * decae(n, tau * d) for r, a, d in
               ((1, 1, 1), (2.76, 0.6, 0.6), (5.4, 0.4, 0.35), (8.93, 0.25, 0.2)))


def bruto_aviso(rng, v):
    n = n_de(0.75)
    voz = grunido(rng, 0.75, (55, 62)[v], (95, 105)[v], aspereza=0.8)
    soplo = filtro_variable(rng.uniform(-1, 1, n), curva(n, 200, 900, 1.5), q=1.4) * curva(n, 0, 1, 2) * 0.5
    return voz + soplo


def bruto_golpe(rng, v):
    n = n_de(0.7)
    golpe = seno(curva(n, (90, 75)[v], 38, 0.5), n) * decae(n, 0.12)
    crujido = pasa_banda(rng.uniform(-1, 1, n), 150, 1800) * decae(n, 0.05) * 0.7
    return saturar(golpe + crujido + granos(rng, n, 14, 0.04, 0.4) * 0.4, 1.8)


def bruto_muerte(rng):
    n = n_de(1.1)
    return pegar(n, (0, grunido(rng, 0.85, 90, 40, aspereza=0.9)),
                 (0.75, seno(curva(n_de(0.35), 60, 35), n_de(0.35)) * decae(n_de(0.35), 0.1)))


def teniente_aviso(rng, v):
    n = n_de(0.6)
    barrido_ = filtro_variable(rng.uniform(-1, 1, n), curva(n, 1500, 7000, 1.2), q=2) * campana(n, 0.35) * 0.6
    brillo = pegar(n, (0.18, metal(n_de(0.42), (1250, 1400)[v], 0.25) * 0.5))
    return barrido_ + brillo + pegar(n, (0.05, grunido(rng, 0.45, 70, 110) * 0.6))


def teniente_golpe(rng, v):
    n = n_de(0.5)
    centro = np.concatenate([curva(n // 2, 400, 2000, 1.5), curva(n - n // 2, 2000, 500, 0.7)])
    x = filtro_variable(rng.uniform(-1, 1, n), centro, q=1.6) * campana(n, 0.5, 1.6, 2.2)
    x += seno(curva(n, 80, 55), n) * campana(n, 0.5) * 0.4
    return x + pegar(n, (0.24, metal(n_de(0.26), (900, 1050)[v], 0.12) * 0.25))


def teniente_grito(rng):
    n = n_de(1.5)
    x = grunido(rng, 1.5, 70, 50, aspereza=0.9, formante=(300, 1200))
    x += grunido(rng, 1.5, 140, 100, aspereza=0.5, formante=(500, 1600)) * 0.4
    return eco(x, 0.11, realim=0.3, mezcla=0.25)


def teniente_muerte(rng):
    n = n_de(1.8)
    return pegar(n, (0, grunido(rng, 1.2, 80, 35, aspereza=0.9, formante=(300, 1100))),
                 (1.1, metal(n_de(0.7), 420, 0.3) * 0.5 + seno(curva(n_de(0.7), 70, 40), n_de(0.7)) * decae(n_de(0.7), 0.08)))


def chisporroteo(rng, n, densidad_ini, densidad_fin):
    chispas = (rng.random(n) < curva(n, densidad_ini, densidad_fin) / SR) * rng.uniform(-1, 1, n)
    return pasa_altos(chispas, 2000)


def fuego_aviso(rng, v):
    n = n_de(0.6)
    rugido = filtro_variable(rng.uniform(-1, 1, n), curva(n, (300, 250)[v], 1500), q=1.2) * curva(n, 0.1, 1, 1.5)
    return saturar(rugido + chisporroteo(rng, n, 20, 160) * 0.25, 3)     # saturado: las chispas no tapan la llama


def fuego_bola(rng, v):
    n = n_de(0.7)
    centro = np.concatenate([curva(n // 3, 600, 1800), curva(n - n // 3, 1800, (500, 400)[v], 0.8)])
    x = filtro_variable(rng.uniform(-1, 1, n), centro, q=1.3) * campana(n, 0.3, 1.2, 1.5)
    return saturar(x + pasa_bajos(rng.uniform(-1, 1, n), 200) * campana(n, 0.3) * 0.6 + chisporroteo(rng, n, 80, 30) * 0.2, 2.5)


def fuego_impacto(rng, v):
    n = n_de(0.9)
    estallido = pasa_bajos(rng.uniform(-1, 1, n), (2500, 3200)[v]) * decae(n, 0.15)
    golpe = seno(curva(n, 70, 40), n) * decae(n, 0.1)
    return saturar(estallido + golpe + chisporroteo(rng, n, 200, 10) * decae(n, 0.4) * 0.3, 1.5)


def tierra_aviso(rng, v):
    n = n_de(0.8)
    t = np.arange(n) / SR
    retumbo = pasa_bajos(rng.uniform(-1, 1, n), 120) * 3 + seno(40, n) * (0.6 + 0.4 * np.sin(2 * np.pi * (9, 12)[v] * t))
    return retumbo * curva(n, 0.2, 1, 1.4) + granos(rng, n, 10, 0.2, 0.75, 1200) * 0.3


def tierra_golpe(rng, v):
    n = n_de(0.9)
    grieta = pasa_altos(rng.uniform(-1, 1, n), 800) * decae(n, 0.02)
    boom = seno(curva(n, (70, 60)[v], 30, 0.6), n) * decae(n, 0.25)
    return saturar(grieta * 0.8 + boom + granos(rng, n, 22, 0.05, 0.7, 1000) * 0.5, 1.6)


def flecha_aviso(rng, v):
    """El arco se tensa: crujido de madera que acelera."""
    n = n_de(0.5)
    fase_ = np.cumsum(curva(n, 40, (120, 140)[v]) / SR)
    impulsos = np.diff(np.floor(fase_), prepend=0) * rng.uniform(0.5, 1, n)
    x = pasa_banda(impulsos, 600, 2500) * 8 * curva(n, 0.4, 1) + pasa_banda(rng.uniform(-1, 1, n), 2000, 5000) * 0.05
    return saturar(x, 4)                                       # comprimido: el crujido se oye entero, no solo los picos


def flecha_disparo(rng, v):
    n = n_de(0.35)
    cuerda = (seno(curva(n, (220, 196)[v], 180), n) + 0.4 * triangulo(curva(n, 440, 360), n)) * decae(n, 0.08)
    silbido = filtro_variable(rng.uniform(-1, 1, n), curva(n, 3000, 1200), q=2) * campana(n, 0.3) * 0.6
    return cuerda + silbido


def flecha_impacto(rng, v):
    n = n_de(0.3)
    golpe = seno(curva(n, (180, 160)[v], 120), n) * decae(n, 0.03)
    return golpe + pasa_banda(rng.uniform(-1, 1, n), 300, 1500) * decae(n, 0.015) + seno(900, n) * decae(n, 0.05) * 0.2


def demonio_grunido(rng, v):
    f0, f1, dur = ((85, 70, 0.55), (100, 130, 0.5), (75, 60, 0.75))[v]
    return grunido(rng, dur, f0, f1, aspereza=0.7)


def ui_blip(f0, f1, dur, ancho=0.25):
    n = n_de(dur)
    return pulso(curva(n, f0, f1), n, ancho) * decae(n, dur / 3)


def ui_objetivo():
    """Checkpoint: arpegio de La menor que sube y se queda en la octava."""
    n = n_de(0.75)
    notas = [(0.0, 440.0), (0.08, 523.25), (0.16, 659.26), (0.24, 880.0)]
    x = pegar(n, *[(t0, ui_blip(f, f, 0.5 if k == 3 else 0.09)) for k, (t0, f) in enumerate(notas)])
    return pasa_bajos(eco(x, 0.12, realim=0.3, mezcla=0.2), 6000)


def nuevos_62(rng):
    lista = []
    for i in range(2):
        lista += [("Bruto_Aviso", i, bruto_aviso(rng, i)), ("Bruto_Golpe", i, bruto_golpe(rng, i)),
                  ("Teniente_Aviso", i, teniente_aviso(rng, i)), ("Teniente_Golpe", i, teniente_golpe(rng, i)),
                  ("Fuego_Aviso", i, fuego_aviso(rng, i)), ("Fuego_Bola", i, fuego_bola(rng, i)),
                  ("Fuego_Impacto", i, fuego_impacto(rng, i)), ("Tierra_Aviso", i, tierra_aviso(rng, i)),
                  ("Tierra_Golpe", i, tierra_golpe(rng, i)), ("Flecha_Aviso", i, flecha_aviso(rng, i)),
                  ("Flecha_Disparo", i, flecha_disparo(rng, i)), ("Flecha_Impacto", i, flecha_impacto(rng, i)),
                  ("UI_Dialogo", i, ui_blip((880, 784)[i], (990, 880)[i], 0.07))]
    for i in range(3):
        lista.append(("Demonio_Grunido", i, demonio_grunido(rng, i)))
    lista += [("Bruto_Muerte", 0, bruto_muerte(rng)), ("Teniente_Grito", 0, teniente_grito(rng)),
              ("Teniente_Muerte", 0, teniente_muerte(rng)), ("UI_Objetivo", 0, ui_objetivo()),
              ("UI_Volver", 0, ui_blip(660, 440, 0.12))]
    return lista


# ------------------------------------------------------------------------------------------- salida
def normalizar(x, categoria):
    x = entrada_suave(np.asarray(x, float))
    x = x * 10 ** (NIVEL[categoria] / 20) / rms_max(x)
    if pico(x) > 10 ** (-1 / 20):
        x *= 10 ** (-1 / 20) / pico(x)
    n = min(len(x), n_de(0.01))
    x[-n:] *= np.linspace(1, 0, n)
    return x


def principal():
    raiz = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    salida = sys.argv[1] if len(sys.argv) > 1 else os.path.join(raiz, "Assets", "_Project", "Audio", "SFX")
    os.makedirs(salida, exist_ok=True)
    rng = np.random.default_rng(31)
    lista = []
    for i in range(3):
        lista += [("Combo_Ataque_Debil", i, barrido(rng, False, i)), ("Combo_Ataque_Fuerte", i, barrido(rng, True, i)),
                  ("Impacto_Debil", i, impacto(rng, False, i)), ("Impacto_Fuerte", i, impacto(rng, True, i)),
                  ("Dano_Recibido", i, dano_recibido(rng))]
    for i in range(2):
        lista += [("Giro", i, giro(rng)), ("Explosion", i, explosion(rng, i)), ("Embestida", i, embestida(rng, i)),
                  ("Soldado_Muerte", i, soldado_muerte(rng)), ("Cancion_Interrumpida", i, cancion_interrumpida(rng, i))]
    lista += nuevos_62(np.random.default_rng(62))    # semilla propia: los de la tarea 31 no cambian
    for categoria, i, x in sorted(lista, key=lambda e: (e[0], e[1])):
        x = normalizar(x, categoria)
        nombre = f"{categoria}_{i + 1:02d}.wav"
        guardar(os.path.join(salida, nombre), x)
        print(f"{nombre:30s} {len(x) / SR:5.2f} s  pico {db(pico(x)):6.1f} dBFS  RMS máx {db(rms_max(x)):6.1f} dBFS")


if __name__ == "__main__":
    principal()
