@echo off
title Roxanne - imported GLB
echo.
echo  Opening imported model (Roxanne.glb via glTFast)
echo.
echo  What you will see:
echo    - Scene: Assets/Roxy/GltfScene.unity
echo    - full Roxanne, 106 bones, correct pose from .glb
echo    - camera in front of the model
echo.
echo  If the scene is empty on open, load:
echo    File > Open Scene > Assets/Roxy/GltfScene.unity
echo.
pause

start "" "D:\Unity\Editor\6000.3.28f1\Editor\Unity.exe" -projectPath "D:\Mind\RoxanneUnity"

exit