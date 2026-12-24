import sys, json
sys.path.insert(0,r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code')
import numpy as np, torch
from track_env import RoxyTrackEnv
from eval_ramp import load_policy
cands=json.load(open(r'D:\Mind\SAIRON\RoxyBase\RoxyTrack\Data\bc\stable_candidates_v2.json'))['selected_clips']
c=[x for x in cands if 'A339' in x['clip_id']][0]
# Проверяем: exporter строит кости через _e = RoxyTrackEnv() ДО env = RoxyTrackEnv() — не вляет ли это на детерминизм?
# главное: make_gif_player вызывает export_player_data.py как подпроцесс, затем screenshot. Совпадают ли frame counts?
# сравним: запустим export_player_data.py напрямую и eval_ramp.run_episode на одном старте
