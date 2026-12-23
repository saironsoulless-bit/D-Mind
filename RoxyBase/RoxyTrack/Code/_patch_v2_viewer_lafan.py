p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\Scripts\RoxyV2Viewer.cs"
s=open(p,encoding="utf-8").read()
s=s.replace('static readonly string[] CLIPS = { "R_Walking", "R_Dwarf_Idle", "R_Fast_Run" };',
            'static readonly string[] CLIPS = { "R_Walking", "R_Dwarf_Idle", "R_Fast_Run", "LAFAN1_walk1_subject1" };\n    IntPtr _dummy;')
s=s.replace('    float[][] _rows;      // per frame: nb*4 local + 3 root = nb*4+3 floats\n    int _nb, _N, _clip = 0, _frame = 0;',
            '    float[][] _rows;      // per frame: nb*4 (local or world) + 3 root = nb*4+3 floats\n    int _nb, _N, _clip = 0, _frame = 0; bool _worldMode = false;')
# Load: for clip 3 read names from lafan1_names.txt and set _worldMode=true
old='''            _names = File.ReadAllLines(dir + "/bones.txt");
            byte[] raw = File.ReadAllBytes(dir + "/" + CLIPS[ci] + ".bin");'''
new='''            _names = File.ReadAllLines(dir + (ci >= 3 ? "/lafan1_names.txt" : "/bones.txt"));
            _worldMode = ci >= 3;
            byte[] raw = File.ReadAllBytes(dir + "/" + CLIPS[ci] + ".bin");'''
assert old in s; s=s.replace(old,new)
old2='''        for (int j = 0; j < _nb; j++)
        {
            Transform t;
            if (_all.TryGetValue(_names[j], out t))
                t.localRotation = new Quaternion(r[j * 4], r[j * 4 + 1], r[j * 4 + 2], r[j * 4 + 3]);
        }'''
new2='''        for (int j = 0; j < _nb; j++)
        {
            Transform t;
            if (_all.TryGetValue(_names[j], out t))
            {
                var q = new Quaternion(r[j * 4], r[j * 4 + 1], r[j * 4 + 2], r[j * 4 + 3]);
                if (_worldMode) t.rotation = q; else t.localRotation = q;
            }
        }'''
assert old2 in s; s=s.replace(old2,new2)
s=s.replace('sb.AppendLine("ROXYTRACK V2 viewer   data_version=" + VERSION);',
            'sb.AppendLine("ROXYTRACK V2 viewer   data_version=" + VERSION + (_worldMode ? " (bvh_local)" : " (ref_local163)"));')
s=s.replace('string log = "";\n        int oldClip = _clip','string log = "";\n        int oldClip = _clip')
open(p,"w",encoding="utf-8").write(s); print("viewer patched for lafan1")
