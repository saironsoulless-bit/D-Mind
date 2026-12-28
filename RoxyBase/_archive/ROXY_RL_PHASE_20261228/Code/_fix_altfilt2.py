p='ppo_vel_shape.py'; s=open(p,encoding='utf-8').read()
old="""        if single is not None:
            if single == self.seg_label: self.seg_len += 1
            else:
                if self.seg_label is not None and self.seg_len > ALT_MIN_FRAMES and self.last_seg_done is not None and self.last_seg_done != self.seg_label:
                    self.n_alt_filt += 1
                if self.seg_label is not None: self.last_seg_done = self.seg_label
                self.seg_label = single; self.seg_len = 1
        else:
            if self.seg_label is not None and self.seg_len > ALT_MIN_FRAMES: self.last_seg_done = self.seg_label
            self.seg_label = None; self.seg_len = 0"""
new="""        if single is not None:
            if single == self.seg_label: self.seg_len += 1
            else:
                if self.seg_label is not None and self.seg_len > ALT_MIN_FRAMES:
                    if self.last_seg_done is not None and self.last_seg_done != self.seg_label: self.n_alt_filt += 1
                    self.last_seg_done = self.seg_label
                self.seg_label = single; self.seg_len = 1
        else:
            if self.seg_label is not None and self.seg_len > ALT_MIN_FRAMES:
                if self.last_seg_done is not None and self.last_seg_done != self.seg_label: self.n_alt_filt += 1
                self.last_seg_done = self.seg_label
            self.seg_label = None; self.seg_len = 0"""
assert old in s; s=s.replace(old,new,1); open(p,'w',encoding='utf-8').write(s); import ast; ast.parse(s); print('alt filter fixed')
