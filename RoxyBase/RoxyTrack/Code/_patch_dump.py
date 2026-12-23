p=r"D:\Mind\SAIRON\RoxyBase\RoxyTrack\Code\unity\Assets\Scripts\RoxyV2Viewer.cs"
s=open(p,encoding="utf-8").read()
# add dump field
s=s.replace("string _shotPath = \"\"; int _shotAt = 40; int _tick = 0; bool _selftest = false; string _selftestDir = \"\";",
 "string _shotPath = \"\"; int _shotAt = 40; int _tick = 0; bool _selftest = false; string _selftestDir = \"\";\n    string _dumpPath = \"\";")
s=s.replace('''            if (args[i] == "-selftest" && i + 1 < args.Length) { _selftest = true; _selftestDir = args[i + 1]; }''',
'''            if (args[i] == "-selftest" && i + 1 < args.Length) { _selftest = true; _selftestDir = args[i + 1]; }
            if (args[i] == "-dump" && i + 1 < args.Length) { _dumpPath = args[i + 1]; }''')
# after startFrame applied, run dump if requested
s=s.replace('''        if (startFrame >= 0 && _N > 0) { _frame = Mathf.Clamp(startFrame, 0, _N - 1); _play = false; }
    }''','''        if (startFrame >= 0 && _N > 0) { _frame = Mathf.Clamp(startFrame, 0, _N - 1); _play = false; }
        if (_dumpPath.Length > 0) Dump();
    }

    void Dump()
    {
        var sb = new StringBuilder();
        sb.AppendLine("clip=" + CLIPS[_clip] + " nb=" + _nb + " N=" + _N + " worldMode=" + _worldMode);
        var seen = new HashSet<string>();
        foreach (var t in _master.GetComponentsInChildren<Transform>(true)) if (!seen.Add(t.name)) sb.AppendLine("DUPNAME " + t.name);
        sb.AppendLine("allCount=" + _all.Count);
        foreach (var n in _names) if (!_all.ContainsKey(n)) sb.AppendLine("MISSING " + n);
        int[] fr = { 0, 5, 15, 30, Mathf.Min(_N - 1, _N / 2) };
        foreach (int f in fr)
        {
            if (f >= _N) continue;
            Apply(f);
            foreach (var n in new[] { "Hips", "Spine", "Left Foot", "Left Arm", "Right Hand" })
            {
                Transform t; if (!_all.TryGetValue(n, out t)) continue;
                sb.AppendLine("f" + f + " " + n + " pos=" + t.position.ToString("F3") + " rot=" + t.rotation.ToString("F3") + " local=" + t.localRotation.ToString("F3") + " lossyScale=" + t.lossyScale.ToString("F2"));
            }
        }
        File.WriteAllText(_dumpPath, sb.ToString());
        Application.Quit();
    }''')
open(p,"w",encoding="utf-8").write(s); print("dump patch ok")
