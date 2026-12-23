p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\bvh2roxy_v2.py"
s=open(p,encoding="utf-8").read()
s=s.replace('"Left Toe": "LeftToe", "Right leg": "RightUpLeg", "Right Knee": "RightLeg", "Right Foot": "RightFoot", "Right Toe": "RightToe"',
            '"Left Toe": "LeftToeBase", "Right leg": "RightUpLeg", "Right Knee": "RightLeg", "Right Foot": "RightFoot", "Right Toe": "RightToeBase"')
s=s.replace('"Left leg": "LeftUpLeg", "Left Knee": "LeftLeg", "Left Foot": "LeftFoot", "Left Toe": "LeftToe",\n                  "Right leg": "RightUpLeg", "Right Knee": "RightLeg", "Right Foot": "RightFoot", "Right Toe": "RightToeBase"',
            '"Left leg": "LeftLeg", "Left Knee": "LeftShin", "Left Foot": "LeftFoot", "Left Toe": "LeftToeBase",\n                  "Right leg": "RightLeg", "Right Knee": "RightShin", "Right Foot": "RightFoot", "Right Toe": "RightToeBase"')
open(p,"w",encoding="utf-8").write(s)
# check MAP keys after
import importlib, sys
sys.path.insert(0, r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code")
import bvh2roxy_v2 as B
print("CMU toes:",B.MAP["CMU_MoCap"]["Left Toe"], B.MAP["CMU_MoCap"]["Right Toe"])
print("SOMA leg:",B.MAP["SOMA_uniform"]["Left leg"],B.MAP["SOMA_uniform"]["Left Knee"],B.MAP["SOMA_uniform"]["Right leg"],B.MAP["SOMA_uniform"]["Right Knee"])
