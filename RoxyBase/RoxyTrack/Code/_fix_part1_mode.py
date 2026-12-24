s=open('_make_ppo_idle_part1.py',encoding='utf-8').read()
old="""old = ('    def start(self):\\n        env = self.env\\n        r = self.rows[int(self.rng.integers(0, len(self.rows)))]\\n'
       '        env._cache.clear(); env.set_clip(r[\"npz\"])\\n')
new = ('    def start(self):\\n        env = self.env\\n'
       '        if self.idle_rows and self.rng.random() < self.p_idle:\\n'
       '            pool = self.idle_rows; self.cur_mode = \"idle\"\\n'
       '        else:\\n'
       '            pool = self.walk_rows if self.walk_rows else self.rows; self.cur_mode = \"walk\"\\n'
       '        r = pool[int(self.rng.integers(0, len(pool)))]\\n'
       '        env._cache.clear(); env.set_clip(r[\"npz\"])\\n')"""
new="""old = ('    def start(self):\\n        env = self.env\\n        r = self.rows[int(self.rng.integers(0, len(self.rows)))]\\n'
       '        env._cache.clear(); env.set_clip(r[\"npz\"])\\n')
new = ('    def start(self, mode=None):\\n        env = self.env\\n'
       '        # mode: \"idle\" / \"walk\" (контроллер композиции по шагам); None -> случайно по p_idle\\n'
       '        if mode is None:\\n'
       '            mode = \"idle\" if (self.idle_rows and self.rng.random() < self.p_idle) else \"walk\"\\n'
       '        if mode == \"idle\" and self.idle_rows:\\n'
       '            pool = self.idle_rows; self.cur_mode = \"idle\"\\n'
       '        else:\\n'
       '            pool = self.walk_rows if self.walk_rows else self.rows; self.cur_mode = \"walk\"\\n'
       '        r = pool[int(self.rng.integers(0, len(pool)))]\\n'
       '        env._cache.clear(); env.set_clip(r[\"npz\"])\\n')"""
assert old in s
s=s.replace(old,new)
open('_make_ppo_idle_part1.py','w',encoding='utf-8').write(s)
print('part1 start(mode) patched')
