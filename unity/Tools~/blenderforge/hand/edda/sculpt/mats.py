import bpy
def M(name,build):
    m=bpy.data.materials.new(name);m.use_nodes=True;nt=m.node_tree;B=nt.nodes['Principled BSDF'];build(nt,B,H(nt));return m
class H:
    def __init__(s,nt): s.nt=nt;s.L=nt.links;s.co=None
    def n(s,t,**k):
        x=s.nt.nodes.new(t)
        for a,b in k.items(): setattr(x,a,b)
        return x
    def pos(s):
        if s.co is None: s.co=s.n('ShaderNodeNewGeometry')
        return s.co
    def noise(s,scale,det=5,rough=.6,vec=None,stretch=None):
        x=s.n('ShaderNodeTexNoise');x.inputs['Scale'].default_value=scale;x.inputs['Detail'].default_value=det;x.inputs['Roughness'].default_value=rough;v=vec or s.pos().outputs['Position']
        if stretch: q=s.n('ShaderNodeVectorMath',operation='MULTIPLY');s.L.new(v,q.inputs[0]);q.inputs[1].default_value=stretch;v=q.outputs[0]
        s.L.new(v,x.inputs['Vector']);return x.outputs['Fac']
    def attr(s,k,vec=False): x=s.n('ShaderNodeAttribute');x.attribute_name=k;return x.outputs['Vector' if vec else 'Fac']
    def ramp(s,f,a,b,A=0.,Bv=1.): x=s.n('ShaderNodeMapRange');s.L.new(f,x.inputs[0]);[x.inputs[i+1].__setattr__('default_value',v) for i,v in enumerate((a,b,A,Bv))];return x.outputs[0]
    def mix(s,f,a,b):
        x=s.n('ShaderNodeMix',data_type='RGBA');s.set(x.inputs[0],f);s.set(x.inputs[6],a);s.set(x.inputs[7],b);return x.outputs[2]
    def m(s,op,a,b=0.,clamp=False): x=s.n('ShaderNodeMath',operation=op,use_clamp=clamp);s.set(x.inputs[0],a);s.set(x.inputs[1],b);return x.outputs[0]
    def set(s,i,v):
        if isinstance(v,tuple): i.default_value=(*v,1) if len(v)==3 else v
        elif isinstance(v,(int,float)): i.default_value=v
        else: s.L.new(v,i)
    def edge(s,lo=.505,hi=.56): return s.ramp(s.pos().outputs['Pointiness'],lo,hi)
    def cave(s,lo=.495,hi=.44): return s.ramp(s.pos().outputs['Pointiness'],lo,hi)
    def bump(s,B,h,d,st=.5): x=s.n('ShaderNodeBump');x.inputs['Strength'].default_value=st;x.inputs['Distance'].default_value=d;s.L.new(h,x.inputs['Height']);s.L.new(x.outputs[0],B.inputs['Normal'])
BRASS=((.13,.086,.040),(.29,.200,.095))
def steel(warm):
    def f(nt,B,h):
        a=h.noise(9,8);b=h.noise(55,6,.7);k=.80 if warm else 1.;c=h.mix(h.ramp(a,.35,.7),(.085*k,.083*k,.080*k),(.31*k,.305*k,.297*k))
        c=h.mix(h.m('MULTIPLY',h.ramp(h.noise(26,7,.7),.56,.74),.55),c,(.115,.082,.055));c=h.mix(h.m('MULTIPLY',h.cave(),.9),c,(.045,.036,.028));e=h.m('MULTIPLY',h.edge(),h.ramp(b,.22,.45));c=h.mix(h.m('MULTIPLY',e,.75),c,(.72,.71,.68));c=h.mix(h.m('MULTIPLY',h.attr('scr'),.8),c,(.06,.05,.045))
        br=h.attr('brass');bc=h.mix(h.ramp(b,.35,.65),*BRASS);bc=h.mix(h.m('MULTIPLY',h.cave(),.9),bc,(.05,.03,.014));bc=h.mix(h.m('MULTIPLY',e,.7),bc,(.58,.46,.28));c=h.mix(br,c,bc)
        h.set(B.inputs['Base Color'],c);B.inputs['Metallic'].default_value=.95;r=h.m('ADD',h.ramp(b,.3,.75,.30,.44),h.ramp(h.noise(7,5),.4,.65,-.05,.10));h.set(B.inputs['Roughness'],r);h.bump(B,h.m('ADD',h.ramp(h.noise(420,2),.35,.75),h.m('MULTIPLY',h.noise(30,4),2.)),.0004,.30)
    return f
def brass(nt,B,h): b=h.noise(90,5);c=h.mix(h.ramp(b,.4,.65),*BRASS);c=h.mix(h.m('MULTIPLY',h.cave(),.9),c,(.05,.03,.014));c=h.mix(h.m('MULTIPLY',h.edge(),.7),c,(.60,.48,.29));h.set(B.inputs['Base Color'],c);B.inputs['Metallic'].default_value=.95;h.set(B.inputs['Roughness'],h.ramp(b,.3,.7,.28,.46))
def leather(k=1.,red=0):
    def f(nt,B,h):
        a=h.noise(12,6);g=h.n('ShaderNodeTexVoronoi',feature='DISTANCE_TO_EDGE');g.inputs['Scale'].default_value=430;h.L.new(h.pos().outputs['Position'],g.inputs['Vector']);c=h.mix(h.ramp(a,.3,.7),*(((.024,.0115,.0075),(.060,.0275,.0165)) if not red else ((.044,.0105,.0085),(.100,.026,.0195))));c=h.mix(h.m('MULTIPLY',h.edge(.505,.55),h.ramp(h.noise(70),.35,.6,0,.75)),c,(.115,.054,.030) if not red else (.22,.075,.05));c=h.mix(h.m('MULTIPLY',h.cave(),.85),c,(.010,.006,.004));c=h.mix(h.ramp(h.attr('stitch'),.25,.7),c,(.15,.09,.05))
        h.set(B.inputs['Base Color'],c);h.set(B.inputs['Roughness'],h.ramp(a,.3,.7,.42,.62));H_=h.m('ADD',h.ramp(g.outputs['Distance'],0,.12),h.m('MULTIPLY',h.noise(60,8),1.5));h.bump(B,H_,.0007,.5)
    return f
def weave(h,sc): 
    s=h.n('ShaderNodeSeparateXYZ');h.L.new(h.attr('uvm',True),s.inputs[0]);w=lambda o:h.m('ABSOLUTE',h.m('SINE',h.m('MULTIPLY',o,sc)));return h.m('ADD',w(s.outputs[0]),w(s.outputs[1]))
TRIM=((.070,.045,.025),(.20,.140,.080))
def wool(nt,B,h,q=1.):
    a=h.noise(11,7);b=h.noise(160,4);c=h.mix(h.ramp(a,.3,.72),(.066+.031*(1-q),.0085+.005*(1-q),.0125+.0055*(1-q)),(.128-.031*(1-q),.0185-.005*(1-q),.0235-.0055*(1-q)));c=h.mix(h.ramp(b,.5,.8,0,.35),c,(.18,.034,.038));c=h.mix(h.m('MULTIPLY',h.cave(.495,.43),.75),c,(.026,.004,.006));c=h.mix(h.m('MULTIPLY',h.attr('dirt'),.55),c,(.055,.022,.014))
    t=h.mix(h.ramp(h.noise(60,6),.35,.65),(.29,.225,.14),(.50,.42,.29));t=h.mix(h.m('MULTIPLY',h.cave(.495,.43),.7),t,(.13,.09,.05));c=h.mix(h.attr('trimc'),c,t);c=h.mix(h.m('MULTIPLY',h.attr('seam'),.60),c,(.018,.004,.005))
    h.set(B.inputs['Base Color'],c);B.inputs['Roughness'].default_value=.86;B.inputs['Sheen Weight'].default_value=.18;B.inputs['Sheen Roughness'].default_value=.4;B.inputs['Specular IOR Level'].default_value=.22;h.bump(B,h.m('ADD',weave(h,2600),h.noise(500,3)),.0005,.5)
def cloakwool(nt,B,h): wool(nt,B,h,.45);B.inputs['Sheen Weight'].default_value=.05
def bone(nt,B,h): a=h.noise(40,6,stretch=(3,3,.7));c=h.mix(h.ramp(a,.3,.7),(.33,.25,.155),(.60,.51,.37));c=h.mix(h.m('MULTIPLY',h.cave(),.8),c,(.12,.075,.035));h.set(B.inputs['Base Color'],c);B.inputs['Roughness'].default_value=.55;h.bump(B,a,.0012,.5)
def trouser(nt,B,h): a=h.noise(14,7);c=h.mix(h.ramp(a,.3,.7),(.030,.021,.0145),(.068,.049,.035));c=h.mix(h.m('MULTIPLY',h.cave(),.7),c,(.008,.006,.004));c=h.mix(h.m('MULTIPLY',h.attr('seam'),.7),c,(.010,.007,.005));h.set(B.inputs['Base Color'],c);B.inputs['Roughness'].default_value=.8;B.inputs['Specular IOR Level'].default_value=.25;h.bump(B,h.m('ADD',weave(h,2200),h.noise(300,4)),.0005,.5)
def flat(c,r,**k):
    def f(nt,B,h):
        B.inputs['Base Color'].default_value=(*c,1);B.inputs['Roughness'].default_value=r
        for a,v in k.items(): B.inputs[a].default_value=v
    return f
def trim(nt,B,h): h.set(B.inputs['Base Color'],h.mix(h.ramp(h.noise(140,4),.35,.65),*TRIM));B.inputs['Roughness'].default_value=.9
GAIN=(1.,1.,1.)
def skin(nt,B,h):
    a=h.noise(28,6);c=h.mix(h.ramp(a,.35,.65),(.45,.245,.165),(.54,.31,.215));c=h.mix(h.attr('red'),c,(.52,.17,.12));c=h.mix(h.attr('lip'),c,(.36,.120,.095));c=h.mix(h.attr('dark'),c,(.14,.065,.048));c=h.mix(h.m('MULTIPLY',h.attr('scar'),h.ramp(h.noise(260,3),.3,.6,.45,1.)),c,(.42,.12,.09));c=h.mix(h.m('MULTIPLY',h.ramp(h.noise(45,5,.7),.58,.75),.22),c,(.30,.15,.10));c=h.mix(h.m('MULTIPLY',h.attr('scalp'),.93),c,(.16,.105,.062));c=h.mix(h.m('MULTIPLY',h.ramp(h.noise(900,2),.62,.75),.18),c,(.26,.12,.07));cc=h.n('ShaderNodeCombineColor');[h.set(cc.inputs[i],h.m('MULTIPLY',h.attr('p'+k),GAIN[i])) for i,k in enumerate('rgb')];c=h.mix(h.attr('pw'),c,cc.outputs[0]);h.set(B.inputs['Base Color'],c);h.set(B.inputs['Roughness'],h.mix(h.attr('lip'),h.ramp(h.noise(60,4),.3,.7,.48,.62),(.32,.32,.32)))
    B.inputs['Subsurface Weight'].default_value=.12;B.inputs['Subsurface Radius'].default_value=(1.,.35,.2);B.inputs['Subsurface Scale'].default_value=.006;B.inputs['Specular IOR Level'].default_value=.4
    v=h.n('ShaderNodeTexVoronoi');v.inputs['Scale'].default_value=1100;h.L.new(h.pos().outputs['Position'],v.inputs['Vector']);h.bump(B,h.m('ADD',h.ramp(v.outputs['Distance'],0,.5),h.noise(350,4)),.00025,.35)
def hairm(c,r=.42,rr=.55,mel=None):
    def f(nt,B,h):
        p=h.n('ShaderNodeBsdfHairPrincipled');p.parametrization='MELANIN' if mel else 'COLOR'
        if mel: p.inputs['Melanin'].default_value=mel;p.inputs['Melanin Redness'].default_value=.35;p.inputs['Random Color'].default_value=.25
        else: p.inputs['Color'].default_value=(*c,1)
        p.inputs['Roughness'].default_value=r;p.inputs['Radial Roughness'].default_value=rr;p.inputs['Random Roughness'].default_value=.2;h.L.new(p.outputs[0],nt.nodes['Material Output'].inputs['Surface'])
    return f
def fur(nt,B,h):
    i=h.n('ShaderNodeHairInfo');c=h.mix(i.outputs['Random'],(.10,.075,.052),(.42,.345,.265));c=h.mix(h.ramp(i.outputs['Intercept'],.0,.7),(.045,.032,.022),c);h.set(B.inputs['Base Color'],c);B.inputs['Roughness'].default_value=.6;B.inputs['Specular IOR Level'].default_value=.3
EYE=(.5,1.,1.)
def eye(png):
    def f(nt,B,h):
        t=h.n('ShaderNodeTexImage');t.image=bpy.data.images.load(png);hs=h.n('ShaderNodeHueSaturation');hs.inputs['Hue'].default_value=EYE[0];hs.inputs['Saturation'].default_value=EYE[1];hs.inputs['Value'].default_value=EYE[2];h.L.new(t.outputs[0],hs.inputs['Color']);h.L.new(hs.outputs[0],B.inputs['Base Color']);B.inputs['Roughness'].default_value=.6;B.inputs['Specular IOR Level'].default_value=.0;tr=h.n('ShaderNodeBsdfTransparent');gl=h.n('ShaderNodeBsdfGlossy');gl.inputs['Roughness'].default_value=.03;m1=h.n('ShaderNodeMixShader');m1.inputs[0].default_value=.05;h.L.new(tr.outputs[0],m1.inputs[1]);h.L.new(gl.outputs[0],m1.inputs[2]);m2=h.n('ShaderNodeMixShader');h.L.new(t.outputs['Alpha'],m2.inputs[0]);h.L.new(m1.outputs[0],m2.inputs[1]);h.L.new(B.outputs[0],m2.inputs[2]);h.L.new(m2.outputs[0],nt.nodes['Material Output'].inputs['Surface'])
    return f
def make(clay=False):
    names='steel steelw brass brassd leather redleather wool trouser bone rubber dark skin'.split()
    if clay:
        c={n:M(n,flat({'steel':(.45,)*3,'steelw':(.45,)*3,'brass':(.5,.47,.4),'brassd':(.5,.47,.4),'bone':(.6,.57,.5),'skin':(.55,.47,.42),'wool':(.38,.30,.30)}.get(n,(.33,.31,.30)),.55)) for n in names};c['hair']=M('hair',hairm((.5,.46,.38)));c['brow']=c['hair'];return c
    d=dict(steel=steel(0),steelw=steel(1),brass=brass,brassd=brass,leather=leather(),redleather=leather(1,1),wool=wool,cloakwool=cloakwool,trouser=trouser,bone=bone,rubber=flat((.018,.017,.016),.75),dark=flat((.01,.008,.006),.8),skin=skin,hair=hairb,brow=hairm(None,mel=.90));return {k:M(k,v) for k,v in d.items()}
def hairb(nt,B,h):
    p=h.n('ShaderNodeBsdfHairPrincipled');p.parametrization='COLOR';i=h.n('ShaderNodeHairInfo');r=h.attr('root');c=h.mix(i.outputs['Random'],(.105,.058,.026),(.60,.405,.225));c=h.mix(r,c,(.050,.028,.014));h.set(p.inputs['Color'],c);p.inputs['Roughness'].default_value=.38;p.inputs['Radial Roughness'].default_value=.5;p.inputs['Random Roughness'].default_value=.2;h.L.new(p.outputs[0],nt.nodes['Material Output'].inputs['Surface'])
