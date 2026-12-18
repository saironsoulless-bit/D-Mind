import bpy, json, sys
paths=[r"C:\SAIRON\RoxyDiag_Retarget\Roxy_master_T-Pose_Tail.fbx", r"C:\SAIRON\RoxyDiag_Retarget\T-Pose@Walking.fbx", r"C:\SAIRON\RoxyDiag_Retarget\T-Pose@Dwarf Idle.fbx"]
out={}
for p in paths:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=p)
    arms=[o for o in bpy.data.objects if o.type=='ARMATURE']
    a=arms[0] if arms else None
    bones=[]
    if a:
        def walk(b,path):
            bones.append({'name':b.name,'path':path+'/'+b.name if path else b.name,'parent':b.parent.name if b.parent else None,
                          'head':[round(v,4) for v in (a.matrix_world @ b.head_local)],
                          'matrix_local':[round(x,4) for row in b.matrix_local for x in row]})
            for c in b.children: walk(c,path+'/'+b.name if path else b.name)
        for b in a.data.bones:
            if b.parent is None: walk(b,'')
    out[p.split(':')[-1]]=dict(objects=[o.name for o in bpy.data.objects],armature=a.name if a else None,bones=bones,
        actions=[{'name':ac.name,'frame_range':list(ac.frame_range)} for ac in bpy.data.actions])
json.dump(out,open('fbx_skeletons.json','w',encoding='utf-8'),indent=1)
for k,v in out.items():
    print(k,'objects',v['objects'][:6],'armature',v['armature'],'bones',len(v['bones']),'actions',v['actions'])
    print(' first bones',[b['name'] for b in v['bones'][:8]])
