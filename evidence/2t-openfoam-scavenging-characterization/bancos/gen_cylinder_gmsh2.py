"""Gmsh v2: conductos alineados con la direccion del chorro.
Uso: python3 gen_cylinder_gmsh2.py <lc> <alpha_h_deg> <out.msh> <esc_scale> <beta_deg>
alpha_h: inclinacion del chorro sobre la horizontal (90 = vertical hacia culata).
Conducto: caja eje=dir(ch)), centro en el punto de pared desplazado levemente hacia dentro.
Cara de entrada: la de centroide mas cercano al extremo exterior esperado.
"""
import sys, math
import gmsh

lc=float(sys.argv[1]); ah=math.radians(float(sys.argv[2])); out=sys.argv[3]
esc_scale=float(sys.argv[4]) if len(sys.argv)>4 else 1.0
beta=math.radians(float(sys.argv[5])) if len(sys.argv)>5 else 0.0
Rb,H=0.07,0.11
gmsh.initialize(); gmsh.model.add("cyl3d")
occ=gmsh.model.occ
cyl=occ.addCylinder(0,0,0,0,0,H,Rb)
def jetdir(sgn):
    # A (+x): base (-cos(ah),0,sin(ah)) rotado en horizontal por -beta; B: (cos(ah),0,sin(ah)) rotado +beta
    if sgn>0:
        hx,hy=-math.cos(beta), math.sin(beta); th=ah-math.pi
    else:
        hx,hy=math.cos(beta), math.sin(beta); th=-ah
    return (hx*math.cos(ah), hy*math.cos(ah), math.sin(ah)), th
ducts=[]; expected={}
for sgn,nm in ((1,"A"),(-1,"B")):
    jd,th=jetdir(sgn)
    L,Wd,Ht=0.07,0.03,0.028
    b=occ.addBox(-L/2,-Wd/2,-Ht/2,L,Wd,Ht)
    occ.rotate([(3,b)],0,0,0,0,1,0,th)
    Wp=(sgn*Rb,0,0.02)
    # centro del conducto: punto de pared desplazado hacia dentro 0.006 (apertura limpia)
    C=(Wp[0]-sgn*0.006, 0, 0.02)
    occ.translate([(3,b)],C[0],C[1],C[2])
    if beta!=0.0:
        occ.rotate([(3,b)],C[0],C[1],C[2],0,0,1,(-beta if sgn>0 else beta))
    ducts.append(b)
    # centroide esperado de la cara exterior: C - jd*(L/2) con jd rotado por beta en horizontal
    b_ang=-beta if sgn>0 else beta
    jx,jy,jz=jd
    # jd ya incluye beta en horizontal; el extremo exterior:
    expected[nm]=(C[0]-jx*L/2, C[1]-jy*L/2, C[2]-jz*L/2)
    print(nm,"dir",tuple(round(v,3) for v in jd),"inlet esperado",tuple(round(v,3) for v in expected[nm]))
ew=0.035*esc_scale
esc=occ.addBox(-ew/2,Rb-0.02,0.07,ew,0.06,0.03)
occ.fragment([(3,cyl)],[(3,ducts[0]),(3,ducts[1]),(3,esc)])
occ.synchronize()
allv=gmsh.model.getEntities(3)
surf=gmsh.model.getEntities(2)
def cent(e):
    x0,y0,z0,x1,y1,z1=gmsh.model.getBoundingBox(e[0],e[1]); return ((x0+x1)/2,(y0+y1)/2,(z0+z1)/2)
def nearest(pt):
    best=None;bd=1e9
    for e in surf:
        c=cent(e); d=math.dist(c,pt)
        if d<bd: bd=d;best=e[1]
    return best,bd
gA,dA=nearest(expected["A"]); gB,dB=nearest(expected["B"])
# escape: cara extrema +y con centro x~0,z~0.085: elegir max y entre candidatas |cx|<0.03, cz>0.05
candE=[e[1] for e in surf if cent(e)[1]>Rb+0.01 and abs(cent(e)[0])<0.03 and cent(e)[2]>0.05]
gE=max(candE,key=lambda t: cent((2,t))[1]) if candE else None
used={gA,gB,gE}
gW=[e[1] for e in surf if e[1] not in used]
print("caras A,B,E:",gA,gB,gE,"dist:",round(dA,4),round(dB,4),"W:",len(gW))
gmsh.model.addPhysicalGroup(2,[gA],1); gmsh.model.setPhysicalName(2,1,"transferA")
gmsh.model.addPhysicalGroup(2,[gB],2); gmsh.model.setPhysicalName(2,2,"transferB")
gmsh.model.addPhysicalGroup(2,[gE],3); gmsh.model.setPhysicalName(2,3,"escape")
gmsh.model.addPhysicalGroup(2,gW,4); gmsh.model.setPhysicalName(2,4,"paredes")
gmsh.model.addPhysicalGroup(3,[v[1] for v in allv],5); gmsh.model.setPhysicalName(3,5,"fluido")
gmsh.option.setNumber("Mesh.CharacteristicLengthMin",lc); gmsh.option.setNumber("Mesh.CharacteristicLengthMax",lc)
gmsh.option.setNumber("Mesh.Algorithm3D",1)
gmsh.model.mesh.generate(3)
gmsh.write(out); print("mesh:",out)
gmsh.finalize()
