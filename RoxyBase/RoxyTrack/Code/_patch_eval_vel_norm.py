p='eval_vel.py'; s=open(p,encoding='utf-8').read()
old="""def load_pol(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    pol.eval(); return pol, ck"""
new="""class NormWrap:
    \"\"\"Обёртка нормализованной политики: ctrl = q_work + alpha*a.\"\"\"
    def __init__(self, pol, qw, alpha):
        self.pol = pol; self.qw = qw; self.alpha = float(alpha); self.asat = []
    def __call__(self, x):
        a = self.pol(x)
        self.asat.append(float((a.abs() > 0.5).float().mean()))
        return torch.as_tensor(self.qw, dtype=torch.float32) + self.alpha * a


def load_pol(path):
    ck = torch.load(path, weights_only=False)
    pol = Policy(ck['obs_dim'], ck['act_dim'], ck.get('hidden', 256))
    pol.load_state_dict({k: v for k, v in ck['state_dict'].items() if not k.startswith('log_std')}, strict=False)
    pol.eval()
    if ck.get('alpha'):
        qw = np.load(os.path.join(BC, 'q_rest_work.npy')).astype(np.float32)
        return NormWrap(pol, qw, ck['alpha']), ck
    return pol, ck"""
assert old in s; s=s.replace(old,new,1)
# report asat in summary
s=s.replace("""    res = dict(ckpt=os.path.basename(a.ckpt), n=a.n_ep, surv_mean=round(float(sv), 2), vfwd_mean=round(float(vf), 3),""","""    res = dict(ckpt=os.path.basename(a.ckpt), n=a.n_ep, surv_mean=round(float(sv), 2), vfwd_mean=round(float(vf), 3),""")
open(p,'w',encoding='utf-8').write(s)
import ast; ast.parse(s); print('eval_vel patched for normalization')
