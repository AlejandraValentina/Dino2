"""Generador v2 de casos OpenFOAM SIN codedFixedValue (parches fisicos multi-bloque).
Canal laminar (entrada uniforme, canal largo), chorro planar, confinado 3D.
Salida: E:\\Dino2-CFD\\work\\<caso>. Uso: python gen_cases_v2.py [canal|chorro|confinado|all]
"""
import pathlib, sys
WORK = pathlib.Path(r"E:\Dino2-CFD\work")
HEADER = """/*--------------------------------*- C++ -*----------------------------------*\\
  =========                 |
  \\\\      /  F ield         | OpenFOAM: The Open Source CFD Toolbox
   \\\\    /   O peration     | Website: www.openfoam.com
    \\\\  /    A nd           | Version: 1912
     \\\\/     M anipulation  |
\\*---------------------------------------------------------------------------*/
FoamFile
{
    version     2.0;
    format      ascii;
    class       {cls};
    object      {obj};
}
// * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * //
"""
def w(p, txt, cls="dictionary"):
    p.parent.mkdir(parents=True, exist_ok=True)
    if "FoamFile" not in txt[:300]:
        txt = HEADER.replace("{cls}", cls).replace("{obj}", p.name) + txt
    p.write_text(txt, encoding="utf-8")

def schemes(transient):
    return ("ddtSchemes { default Euler; }\n" if transient else "ddtSchemes { default steadyState; }\n") + """
gradSchemes { default Gauss linear; }
divSchemes {
    default none;
    div(phi,U) bounded Gauss linearUpwind grad(U);
    div(phi,T) bounded Gauss linearUpwind grad(T);
    div((nuEff*dev2(grad(U)))) Gauss linear;
    div((nuEff*dev2(T(grad(U))))) Gauss linear;
}
laplacianSchemes { default Gauss linear corrected; }
interpolationSchemes { default linear; }
snGradSchemes { default corrected; }
wallDist { method meshWave; }
"""
def solutions(transient):
    core = """
solvers {
    p { solver GAMG; smoother GaussSeidel; tolerance 1e-07; relTol 0.05; }
    pFinal { solver GAMG; smoother GaussSeidel; tolerance 1e-08; relTol 0; }
    p_rgh { solver GAMG; smoother GaussSeidel; tolerance 1e-07; relTol 0.05; }
    p_rghFinal { solver GAMG; smoother GaussSeidel; tolerance 1e-08; relTol 0; }
    U { solver smoothSolver; smoother symGaussSeidel; tolerance 1e-07; relTol 0.1; }
    UFinal { solver smoothSolver; smoother symGaussSeidel; tolerance 1e-08; relTol 0; }
    T { solver GAMG; smoother GaussSeidel; tolerance 1e-08; relTol 0.01; }
    TFinal { solver GAMG; smoother GaussSeidel; tolerance 1e-09; relTol 0; }
    k { solver smoothSolver; smoother symGaussSeidel; tolerance 1e-07; relTol 0.1; }
    kFinal { $k; relTol 0; }
    omega { solver smoothSolver; smoother symGaussSeidel; tolerance 1e-07; relTol 0.1; }
    omegaFinal { $omega; relTol 0; }
    epsilon { solver smoothSolver; smoother symGaussSeidel; tolerance 1e-07; relTol 0.1; }
    epsilonFinal { $epsilon; relTol 0; }
}
"""
    pim = "PIMPLE { nOuterCorrectors 2; nCorrectors 3; nNonOrthogonalCorrectors 1; }\n" if transient else \
          "SIMPLE { nNonOrthogonalCorrectors 1; consistent yes; }\nrelaxationFactors { fields { p 0.3; } equations { U 0.7; T 0.7; } }\n"
    return core + pim

def control(app,tend,dt,wint,dtmax,extra=""):
    return f"""application {app};
startFrom startTime; startTime 0; stopAt endTime; endTime {tend};
deltaT {dt}; writeControl adjustable; writeInterval {wint}; purgeWrite 0;
adjustTimeStep yes; maxCo 0.8; maxDeltaT {dtmax};
{extra}
"""

def common(d, app, tend, dt, wint, transient, nu, turb):
    w(d/"system/controlDict", control(app,tend,dt,wint,0.05 if transient else 10))
    w(d/"system/fvSchemes", schemes(transient))
    w(d/"system/fvSolution", solutions(transient))
    w(d/"constant/transportProperties", f"transportModel Newtonian;\nnu {nu};\nbeta 0;\nTRef 0;\nCp 1;\nPr 1;\nPrt 1;\n")
    if turb=="laminar":
        w(d/"constant/turbulenceProperties", "simulationType laminar;\n")
    elif turb=="kOmegaSST":
        w(d/"constant/turbulenceProperties", "simulationType RAS;\nRASModel kOmegaSST;\nturbulence on;\nprintCoeffs on;\n")
    else:
        w(d/"constant/turbulenceProperties", "simulationType RAS;\nRASModel kEpsilon;\nturbulence on;\nprintCoeffs on;\n")
    w(d/"constant/g", "dimensions [0 1 -2 0 0 0 0];\nvalue (0 0 0);\n", cls="uniformDimensionedVectorField")

def zero_scalar(patches):
    b="\n".join(f" {n} {{ type {t}; {v} }}" for n,t,v in patches)
    return f"dimensions [0 2 -1 0 0 0 0];\ninternalField uniform 0;\nboundaryField {{\n{b}\n}}\n"

def Ufield(uval, patches):
    b="\n".join(f" {n} {{ type {t}; {v} }}" for n,t,v in patches)
    return f"dimensions [0 1 -1 0 0 0 0];\ninternalField uniform {uval};\nboundaryField {{\n{b}\n}}\n"
def Tfield(tval, patches):
    b="\n".join(f" {n} {{ type {t}; {v} }}" for n,t,v in patches)
    return f"dimensions [0 0 0 1 0 0 0];\ninternalField uniform {tval};\nboundaryField {{\n{b}\n}}\n"
PFIELD = "dimensions [0 2 -2 0 0 0 0];\ninternalField uniform 0;\nboundaryField {\n%s\n}\n"

# ---------------- Canal ----------------
def canal():
    d=WORK/"canal"
    common(d,"simpleFoam",1000,1,100,False,0.01,"laminar")
    w(d/"system/blockMeshDict", """
convertToMeters 1;
vertices ( (0 0 0) (30 0 0) (30 2 0) (0 2 0) (0 0 0.5) (30 0 0.5) (30 2 0.5) (0 2 0.5) );
blocks ( hex (0 1 2 3 4 5 6 7) (150 20 5) simpleGrading (1 1 1) );
boundary (
 inlet { type patch; faces ((0 4 7 3)); }
 outlet { type patch; faces ((1 2 6 5)); }
 paredesY { type wall; faces ((0 1 5 4) (3 7 6 2)); }
 paredesZ { type wall; faces ((0 3 2 1) (4 5 6 7)); }
);
mergePatchPairs ();
""")
    w(d/"0/U", Ufield("(0 0 0)", [("inlet","fixedValue","value uniform (1.3333 0 0);"),
        ("outlet","pressureInletOutletVelocity","value uniform (1.3333 0 0);"),
        ("paredesY","noSlip",""),("paredesZ","noSlip","")]), cls="volVectorField")
    w(d/"0/p", PFIELD % " inlet { type zeroGradient; } outlet { type fixedValue; value uniform 0; } paredesY { type zeroGradient; } paredesZ { type zeroGradient; }", cls="volScalarField")
    w(d/"0/T", Tfield("0", [("inlet","fixedValue","value uniform 0;"),("outlet","inletOutlet","inletValue uniform 0; value uniform 0;"),
        ("paredesY","zeroGradient",""),("paredesZ","zeroGradient","")]), cls="volScalarField")
    pts = " ".join(f"({x} {y} 0.25)" for x in (5,15,25) for y in (0.1,0.5,1.0,1.5,1.9))
    cd=(d/"system/controlDict").read_text()+f"\nfunctions {{ probes {{ type probes; libs (fieldFunctionObjects); fields (U); probeLocations ({pts}); executeControl writeTime; writeInterval 100; }} }}\n"
    w(d/"system/controlDict", cd)

# ---------------- Chorro planar multi-bloque ----------------
def chorro():
    d=WORK/"chorro"
    common(d,"buoyantBoussinesqPimpleFoam",30,0.02,2,True,1e-3,"laminar")
    # 3 bloques en y: [-6,-0.5],[-0.5,0.5],[0.5,6]; x 0..30; z 1 celda empty
    w(d/"system/blockMeshDict", """
convertToMeters 1;
vertices (
 (-0.0 -6 -0.01) (30 -6 -0.01) (30 -0.5 -0.01) (0 -0.5 -0.01)
 (0 0.5 -0.01) (30 0.5 -0.01) (30 6 -0.01) (0 6 -0.01)
 (0 -6 0.01) (30 -6 0.01) (30 -0.5 0.01) (0 -0.5 0.01)
 (0 0.5 0.01) (30 0.5 0.01) (30 6 0.01) (0 6 0.01)
);
blocks (
 hex (0 1 2 3 8 9 10 11) (150 55 1) simpleGrading (1 1 1)
 hex (3 2 5 4 11 10 13 12) (150 10 1) simpleGrading (1 1 1)
 hex (4 5 6 7 12 13 14 15) (150 55 1) simpleGrading (1 1 1)
);
boundary (
 inlet { type patch; faces ((3 4 12 11)); }
 paredIzq { type wall; faces ((0 3 11 8) (4 7 15 12)); }
 outlet { type patch; faces ((1 2 10 9) (2 5 13 10) (5 6 14 13)); }
 arribaAbajo { type patch; faces ((0 1 9 8) (7 6 14 15)); }
 frente { type empty; faces ((0 1 2 3) (3 2 5 4) (4 5 6 7)); }
 detras { type empty; faces ((8 9 10 11) (11 10 13 12) (12 13 14 15)); }
);
mergePatchPairs ();
""")
    w(d/"0/U", Ufield("(0 0 0)", [("inlet","fixedValue","value uniform (1 0 0);"),
        ("paredIzq","noSlip",""),("outlet","pressureInletOutletVelocity","value uniform (0 0 0);"),
        ("arribaAbajo","slip",""),("frente","empty",""),("detras","empty","")]), cls="volVectorField")
    w(d/"0/p_rgh", PFIELD % " inlet { type zeroGradient; } paredIzq { type zeroGradient; } outlet { type fixedValue; value uniform 0; } arribaAbajo { type zeroGradient; } frente { type empty; } detras { type empty; }", cls="volScalarField")
    w(d/"0/T", Tfield("0", [("inlet","fixedValue","value uniform 1;"),("paredIzq","zeroGradient",""),
        ("outlet","inletOutlet","inletValue uniform 0; value uniform 0;"),("arribaAbajo","zeroGradient",""),
        ("frente","empty",""),("detras","empty","")]), cls="volScalarField")
    zp=[("inlet","zeroGradient",""),("paredIzq","zeroGradient",""),("outlet","zeroGradient",""),("arribaAbajo","zeroGradient",""),("frente","empty",""),("detras","empty","")]
    w(d/"0/alphat", zero_scalar(zp), cls="volScalarField")
    w(d/"0/nut", "dimensions [0 2 -1 0 0 0 0];\ninternalField uniform 0;\nboundaryField {\n"+"\n".join(f" {n} {{ type {t}; }}" for n,t,_ in zp)+"\n}\n", cls="volScalarField")
    probes = "probes { type probes; libs (fieldFunctionObjects); fields (T); probeLocations (" + " ".join(f"({x} 0 0)" for x in range(1,26)) + "); executeControl writeTime; writeInterval 1; }"
    cd=(d/"system/controlDict").read_text()+"\nfunctions { "+probes+" }\n"; w(d/"system/controlDict", cd)

# ---------------- Confinado 3D multi-bloque ----------------
def confinado():
    d=WORK/"confinado"
    common(d,"buoyantBoussinesqPimpleFoam",25,0.02,2.5,True,1e-3,"laminar")
    # 9 bloques: x 0..10 (100), y [0,1.5,2.5,4], z [0,1.5,2.5,4]; centro = inlet/outlet patches
    # vertices por capa z
    def blk(x0,x1,y0,y1,z0,z1,nx,ny,nz,idx):
        return f" hex ({idx}) ({nx} {ny} {nz}) simpleGrading (1 1 1)\n"
    # construir vertices rejilla 4x4x2 en x/y/z-nodos
    xs=[0,10]; ys=[0,1.5,2.5,4]; zs=[0,1.5,2.5,4]
    verts=[]; 
    for z in zs:
        for y in ys:
            for x in xs: verts.append((x,y,z))
    # indice vertice (xi, yi, zi) -> ((zi*4)+yi)*2+xi
    def V(xi,yi,zi): return (zi*4+yi)*2+xi
    blocks=[]; faces_in=[]; faces_out=[]; faces_wall=[]
    bidx=0
    # bloques: xi fijo 0..1 en x (un bloque axial), yi 0..2, zi 0..2 -> 9 bloques
    for zi in range(3):
        for yi in range(3):
            v=[V(0,yi,zi),V(1,yi,zi),V(1,yi+1,zi),V(0,yi+1,zi),V(0,yi,zi+1),V(1,yi,zi+1),V(1,yi+1,zi+1),V(0,yi+1,zi+1)]
            ny = 9 if yi in (0,2) else 6; nz = 9 if zi in (0,2) else 6
            blocks.append(f" hex ({' '.join(map(str,v))}) (60 {ny} {nz}) simpleGrading (1 1 1)")
    vin = f"({V(0,1,1)} {V(0,1,2)} {V(0,2,2)} {V(0,2,1)})"
    vout = f"({V(1,1,1)} {V(1,2,1)} {V(1,2,2)} {V(1,1,2)})"
    # caras de pared: unir todas las exteriores restantes por listas explicitas es largo;
    # se generan todas las caras de bloque en contorno agrupadas por parche logico abajo (paredes).
    wallfaces=set()
    # caras exteriores: para cada bloque, caras en x=0 (si no centro), x=10 (si no centro), y=0/4, z=0/4
    for zi in range(3):
        for yi in range(3):
            v=[V(0,yi,zi),V(1,yi,zi),V(1,yi+1,zi),V(0,yi+1,zi),V(0,yi,zi+1),V(1,yi,zi+1),V(1,yi+1,zi+1),V(0,yi+1,zi+1)]
            # hexa faces: (3 2 1 0) x0-inlet side..., usamos caras estandar
            f = [(0,4,7,3),(1,2,6,5),(0,1,5,4),(3,7,6,2),(0,3,2,1),(4,5,6,7)]
            sides = ['x0','x1','y0','y1','z0','z1']
            for si,face in zip(sides,f):
                if si=='y0' and yi!=0: continue
                if si=='y1' and yi!=2: continue
                if si=='z0' and zi!=0: continue
                if si=='z1' and zi!=2: continue
                quad=tuple(v[k] for k in face)
                if yi==1 and zi==1 and si=='x0': continue
                if yi==1 and zi==1 and si=='x1': continue
                wallfaces.add((si,quad))
    # agrupar paredes (todas menos inlet/outlet centro) en un parche 'paredes'
    wl = "\n".join(f"  ({q[0]} {q[1]} {q[2]} {q[3]})" for _,q in sorted(wallfaces))
    bm = f"""
convertToMeters 1;
vertices (
{chr(10).join(' ('+str(a)+' '+str(b)+' '+str(c)+')' for a,b,c in verts)}
);
blocks (
{chr(10).join(blocks)}
);
boundary (
 inlet {{ type patch; faces ({vin}); }}
 outlet {{ type patch; faces ({vout}); }}
 paredes {{ type wall; faces (
{wl}
 ); }}
);
mergePatchPairs ();
"""
    w(d/"system/blockMeshDict", bm)
    w(d/"0/U", Ufield("(0 0 0)", [("inlet","fixedValue","value uniform (1 0 0);"),
        ("outlet","pressureInletOutletVelocity","value uniform (0 0 0);"),("paredes","noSlip","")]), cls="volVectorField")
    w(d/"0/p_rgh", PFIELD % " inlet { type zeroGradient; } outlet { type fixedValue; value uniform 0; } paredes { type zeroGradient; }", cls="volScalarField")
    w(d/"0/T", Tfield("0", [("inlet","fixedValue","value uniform 1;"),("outlet","inletOutlet","inletValue uniform 0; value uniform 0;"),
        ("paredes","zeroGradient","")]), cls="volScalarField")
    zp=[("inlet","zeroGradient",""),("outlet","zeroGradient",""),("paredes","zeroGradient","")]
    w(d/"0/alphat", zero_scalar(zp), cls="volScalarField")
    w(d/"0/nut", zero_scalar(zp), cls="volScalarField")

if __name__=="__main__":
    which=sys.argv[1] if len(sys.argv)>1 else "all"
    if which in ("all","canal"): canal(); print("canal ok")
    if which in ("all","chorro"): chorro(); print("chorro ok")
    if which in ("all","confinado"): confinado(); print("confinado ok")
