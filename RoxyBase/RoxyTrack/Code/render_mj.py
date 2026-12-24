"""render_mj.py — надёжный offscreen-рендер MuJoCo (без mujoco.Renderer).

Причина: mujoco.Renderer в этой сборке создаёт сцену с maxgeom=0 -> «Pre-allocated visual geom
buffer is full. Increase maxgeom above 0» -> чёрные кадры. Здесь сцена создаётся явно
MjvScene(model, maxgeom=N), рендер через mjr_render + mjr_readPixels.
"""
import numpy as np
import mujoco


class Offscreen:
    def __init__(self, model, width=400, height=320, maxgeom=3000):
        self.m = model
        self.w = width
        self.h = height
        self.scene = mujoco.MjvScene(model, maxgeom=maxgeom)
        self.opt = mujoco.MjvOption()
        self.ctx = mujoco.MjrContext(model, mujoco.mjtFontScale.mjFONTSCALE_150)
        self.cam = mujoco.MjvCamera()
        self.cam.type = mujoco.mjtCamera.mjCAMERA_TRACKING
        self.viewport = mujoco.MjrRect(0, 0, width, height)
        self.rgb = np.zeros((height, width, 3), dtype=np.uint8)

    def set_tracking(self, body_name, distance=2.4, azimuth=90.0, elevation=-10.0):
        try:
            self.cam.trackbodyid = self.m.body(body_name).id
        except Exception:
            self.cam.trackbodyid = 0
        self.cam.distance = distance
        self.cam.azimuth = azimuth
        self.cam.elevation = elevation

    def render(self, data):
        mujoco.mjv_updateScene(self.m, data, self.opt, None, self.cam, mujoco.mjtCatBit.mjCAT_ALL, self.scene)
        mujoco.mjr_render(self.viewport, self.scene, self.ctx)
        mujoco.mjr_readPixels(self.rgb, None, self.viewport, self.ctx)
        return self.rgb[::-1].copy()          # mjr_readPixels отдаёт снизу вверх


if __name__ == "__main__":
    import os, sys
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    from track_env import RoxyTrackEnv
    env = RoxyTrackEnv()
    env.set_clip(os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))),
                              "Data", "dataset_v4", "npz", "LAFAN1", "000065.npz"))
    env.reset(frame=0)
    off = Offscreen(env.m, 400, 320)
    off.set_tracking("Hips")
    img = off.render(env.d)
    print("maxgeom", off.scene.maxgeom, "ngeom", off.scene.ngeom,
          "RGB mean %.2f std %.2f max %d nonzero %.2f%%" % (img.mean(), img.std(), img.max(),
                                                            100 * (img.max(axis=2) > 8).mean()))
