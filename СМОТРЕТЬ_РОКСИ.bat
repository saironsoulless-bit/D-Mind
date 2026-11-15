@echo off
title Roxanne - Unity scene
echo.
echo  Opening Roxanne scene in Unity 6.3 LTS
echo.
echo  What to check:
echo    - Hierarchy: Root_jnt_02 + 62 child bones
echo    - Scene view: Roxanne body (60 OBJ meshes from scene.gltf)
echo    - Inspector on any bone: ArticulationBody + RoxyMuscle
echo.
echo  The model is NOT made of cubes - these are her real meshes:
echo    Head_jnt_06.obj    1538 KB  (head)
echo    Root_jnt_02.obj     507 KB  (pelvis)
echo    Spine1_jnt_04.obj   431 KB  (torso)
echo    TailF_jnt_067.obj   358 KB  (tail)
echo    Jaw / Eyes / Hair / Fingers ...
echo.
echo  NOTE: scene is saved but if the body looks wrong, run:
echo    Assets/Roxy/Editor/BuildRoxyBody.cs  (menu or executeMethod)
echo.
pause

start "" "D:\Unity\Editor\6000.3.28f1\Editor\Unity.exe" -projectPath "D:\Mind\RoxanneUnity"

exit
