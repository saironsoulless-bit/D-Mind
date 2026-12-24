p="fingers.py"
s=open(p,encoding="utf-8").read()
s=s.replace('''        b = open(p, "rb").read()
        T, nb = np.frombuffer(b[:8], dtype=np.int32)
        q = np.frombuffer(b[8:8 + T * nb * 16], dtype=np.float32).reshape(T, nb, 4)
        print("==", fn, "T=%d, bones=%d" % (T, nb))
        verify(q, names)''','''        b = open(p, "rb").read()
        T, nb = np.frombuffer(b[:8], dtype=np.int32)
        stride = nb * 4 + 3
        rows = np.frombuffer(b[8:8 + T * stride * 4], dtype=np.float32).reshape(T, stride)
        q = rows[:, :nb * 4].reshape(T, nb, 4)[:, :, [3, 0, 1, 2]].copy()   # xyzw -> wxyz
        for t in range(1, T):
            dd = np.sum(q[t] * q[t - 1], axis=-1); q[t, dd < 0] *= -1        # sign-align
        print("==", fn, "T=%d, bones=%d (stride %d)" % (T, nb, stride))
        verify(q, names)''')
open(p,"w",encoding="utf-8").write(s); print("stride fixed")
