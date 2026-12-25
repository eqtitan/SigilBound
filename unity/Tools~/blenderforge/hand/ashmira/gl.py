import json,struct,sys
d=open(sys.argv[1],'rb').read();n=struct.unpack('<I',d[12:16])[0];j=json.loads(d[20:20+n])
print({k:(len(v) if isinstance(v,list) else v) for k,v in j.items()});print(j.get('materials'),j.get('images'),j.get('textures'));print(json.dumps(j['meshes'])[:1500]);print([ (i,x.get('name'),x.get('children'),x.get('mesh'),x.get('skin')) for i,x in enumerate(j['nodes'])][:100]);print(j['skins'][0].keys(),len(j['skins'][0]['joints']))
print([a['name'] for a in j.get('animations',[])][:9])
