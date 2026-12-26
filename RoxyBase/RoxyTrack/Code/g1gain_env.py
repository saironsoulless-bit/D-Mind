"""g1gain_env.py — фабрика среды Roxy с актуаторами по образцу G1 (roxy_track_v3_g1gain.xml).

Патчит roxy_model.POS_XML на новый XML до создания RoxyTrackEnv — код среды (наблюдения, шаги, рефлексы)
не меняется. Использование:
    from g1gain_env import make_env
    env = make_env(reflex=0.3)
"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import roxy_model

G1GAIN_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')
_orig = roxy_model.POS_XML


def use_g1gain():
    roxy_model.POS_XML = G1GAIN_XML


def use_g1gain_sole():
    roxy_model.POS_XML = os.path.join(HERE, 'roxy_track_v3_g1gain_sole.xml')


def use_position():
    roxy_model.POS_XML = _orig


def make_env(reflex=True, reflex_scale=0.3):
    use_g1gain()
    from track_env import RoxyTrackEnv
    env = RoxyTrackEnv()
    if reflex:
        r = env.ensure_reflex(True, True)
        r.spring *= reflex_scale; r.damper *= reflex_scale; r.vest_k *= reflex_scale
    return env
