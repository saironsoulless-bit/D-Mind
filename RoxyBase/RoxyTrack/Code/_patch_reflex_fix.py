p=r"reflex_mj.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        self.vest_bodies = [m.body(b.replace(" ", "_")).id for b in VEST_BODIES if m.body(b.replace(" ", "_")).id >= 0]''',
'''        self.vest_bodies = [int(m.body(b.replace(" ", "_")).id) for b in VEST_BODIES if int(m.body(b.replace(" ", "_")).id) >= 0]''')
s=s.replace('''                    for b in self.vest_bodies:
                        for jn_id in range(m.body(b).jntnum):
                            j = m.body(b).jntadr + jn_id''',
'''                    for b in self.vest_bodies:
                        bj = m.body(b)
                        for jn_id in range(int(bj.jntnum)):
                            j = int(bj.jntadr) + jn_id''')
open(p,"w",encoding="utf-8").write(s); print("body id int fix")
