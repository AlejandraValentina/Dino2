"""Genera casos OpenFOAM (v1912) para verificacion y banco cilindro 3D.
Trabajo en E:\\Dino2-CFD\\work\\<caso> (fuera de Git); copias de configuracion en el repo.
Casos: canal (Poiseuille laminar), chorro cuña axisimetrico, confinado, cilindro3D (gmsh).
Uso: python gen_cases.py [canal|chorro|confinado|cilindro]
"""
import math, pathlib, sys
WORK = pathlib.Path(r"E:\Dino2-CFD\work")
REPO = pathlib.Path(__file__).parent.parent

HEADER = """/*--------------------------------*- C++ -*----------------------------------*\\
  =========                 |
  \\\\      /  F ield         | OpenFOAM: The Open Source CFD Toolbox
   \\\\    /   O peration     | Website: www.openfoam.com
    \\\\  /    A nd           | Version: 1912
     \\\\/     M anipulation  |
\\*---------------------------------------------------------------------------*/
FoamFile
{{
    version     2.0;
    format      ascii;
    class       {cls};
    object      {obj};
}}
// * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * * //
"""
def w(p, txt):
    p.parent.mkdir(parents=True, exist_ok=True)
    if txt.lstrip().startswith("/*") is False and "FoamFile" not in txt[:200]:
        cls = "dictionary"
        if p.name in ("U","p","T"): cls = "volVectorField" if p.name=="U" else "volScalarField"
        if p.name == "g": cls = "uniformDimensionedVectorField"
        txt = HEADER.format(cls=cls, obj=p.name) + txt
    p.write_text(txt, encoding="utf-8")

COMMON_SCHEMES = """
ddtSchemes { default steadyState; }
gradSchemes { default Gauss linear; }
divSchemes {
    default none;
    div(phi,U) bounded Gauss linearUpwind grad(U);
    div(phi,T) bounded Gauss linearUpwind grad(T);
    div((nuEff*dev2(grad(U)))) Gauss linear;
}
laplacianSchemes { default Gauss linear corrected; }
interpolationSchemes { default linear; }
snGradSchemes { default corrected; }
wallDist { method meshWave; }
"""
CONTROL = """application {app};
startFrom startTime; startTime 0; stopAt endTime; endTime {tend};
deltaT {dt}; writeControl adjustable; writeInterval {wint}; purgeWrite 0;
adjustTimeStep yes; maxCo 0.8; maxDeltaT {dtmax};
"""
SOL_SIMPLE = """
solvers {
    p { solver GAMG; smoother GaussSeidel; tolerance 1e-07; relTol 0.01; }
    pFinal { $p; relTol 0; }
    U { solver smoothSolver; smoother symGaussSeidel; tolerance 1e-07; relTol 0.1; }
    UFinal { $U; relTol 0; }
    T { solver GAMG; smoother GaussSeidel; tolerance 1e-08; relTol 0.01; }
    TFinal { $T; relTol 0; }
}
PIMPLE { nOuterCorrectors 2; nCorrectors 2; nNonOrthogonalCorrectors 0; }
relaxationFactors { fields { p 0.3; } equations { U 0.7; T 0.7; } }
"""
SOL_PIMPLE = """
solvers {
    p { solver GAMG; smoother GaussSeidel; tolerance 1e-07; relTol 0.05; }
    pFinal { $p; tolerance 1e-08; relTol 0; }
    U { solver smoothSolver; smoother symGaussSeidel; tolerance 1e-07; relTol 0.1; }
    UFinal { $U; relTol 0; }
    T { solver GAMG; smoother GaussSeidel; tolerance 1e-08; relTol 0.01; }
    TFinal { $T; relTol 0; }
}
PIMPLE { nOuterCorrectors 2; nCorrectors 3; nNonOrthogonalCorrectors 1; }
"""
TRANSPORT = """transportModel Newtonian; nu {nu};"""
G_ZERO = "g { case ignore; }\n"  # placeholder replaced below

def turbulence(model, nu, I=0.05):
    if model=="laminar":
        return "simulationType laminar;"
    ks = "kOmegaSST" if model=="kOmegaSST" else "RAS"
    return f"""simulationType RAS;
RASModel { 'kOmegaSST' if model=='kOmegaSST' else 'kEpsilon' };
turbulence on; printCoeffs on; coefficients {{ Cmu 0.09; }}""" if model=="kEpsilon" else \
           f"""simulationType RAS; RASModel kOmegaSST; turbulence on; printCoeffs on;"""

def field_U(internal, patches):
    b = "\n".join(f"    {n} {v}" for n,v in patches.items())
    return f"""dimensions [0 1 -1 0 0 0 0];
internalField uniform {internal};
boundaryField {{
{b}
}}
"""

def write_case(name, app, tend, dt, wint, dtmax, schemes_transient, nu, turb_model, U0, T0patches=None, extra0=""):
    d = WORK/name
    w(d/"system/controlDict", CONTROL.format(app=app,tend=tend,dt=dt,wint=wint,dtmax=dtmax))
    w(d/"system/fvSchemes", ("ddtSchemes { default transient; }" if schemes_transient else "ddtSchemes { default steadyState; }") + COMMON_SCHEMES.split("ddtSchemes",1)[1].split("}",1)[1].join(["",""]) if False else (("ddtSchemes { default transient; }" if schemes_transient else "ddtSchemes { default steadyState; }")+COMMON_SCHEMES.split("ddtSchemes { default steadyState; }",1)[1] if not schemes_transient else "ddtSchemes { default transient; }"+COMMON_SCHEMES.split("ddtSchemes { default steadyState; }",1)[1]))
    w(d/"system/fvSolution", SOL_PIMPLE if schemes_transient else SOL_SIMPLE)
    w(d/"constant/transportProperties", TRANSPORT.format(nu=nu))
    w(d/"constant/turbulenceProperties", turbulence(turb_model, nu))
    w(d/"constant/g", "dimensions [0 1 -2 0 0 0 0];\nuniform (0 0 0);")
    return d

# ---------------- Canal laminar (Poiseuille) ----------------
def canal():
    name="canal"; d=WORK/name
    write_case(name,"simpleFoam",tend=1000,dt=1,wint=100,dtmax=1,schemes_transient=False,nu=0.01,turb_model="laminar",U0="(0 0 0)")
    w(d/"system/blockMeshDict", """
convertToMeters 1;
vertices (
 (0 0 0) (10 0 0) (10 2 0) (0 2 0) (0 0 0.2) (10 0 0.2) (10 2 0.2) (0 2 0.2)
);
blocks ( hex (0 1 2 3 4 5 6 7) (100 20 2) simpleGrading (1 1 1) );
edges ();
boundary (
 inlet { type patch; faces ((0 4 7 3)); }
 outlet { type patch; faces ((1 2 6 5)); }
 paredesY { type wall; faces ((0 1 5 4) (3 7 6 2)); }
 paredesZ { type wall; faces ((0 3 2 1) (4 5 6 7)); }
);
mergePatchPairs ();
""")
    # inlet parabolico via tabla (codedFixedValue simple: perfil analitico con coded)
    U = """dimensions [0 1 -1 0 0 0 0];
internalField uniform (0 0 0);
boundaryField {
 inlet { type codedFixedValue; codedIncludes ( "write.H" ); name inletProfile; value uniform (1 0 0);
   code #{ const fvPatch& p = patch(); vectorField& U = *this;
     const scalarField& y = p.patch().Cf().component(vector::Y);
     forAll(U,i) U[i] = vector(2*4*y[i]*(2-y[i])/4, 0, 0); #}; }
 outlet { type pressureInletOutletVelocity; value uniform (1 0 0); }
 paredesY { type noSlip; }
 paredesZ { type noSlip; }
}
"""
    w(d/"0/U", U)
    w(d/"0/p", "dimensions [0 2 -2 0 0 0 0];\ninternalField uniform 0;\nboundaryField { inlet { type zeroGradient; } outlet { type fixedValue; value uniform 0; } paredesY { type zeroGradient; } paredesZ { type zeroGradient; ; } }\n")
    w(d/"0/T", "dimensions [0 0 0 1 0 0 0];\ninternalField uniform 0;\nboundaryField { inlet { type fixedValue; value uniform 0; } outlet { type inletOutlet; inletValue uniform 0; value uniform 0; } paredesY { type zeroGradient; } paredesZ { type zeroGradient; ; } }\n")

# ---------------- Chorro cuña axisimetrico ----------------
def chorro():
    name="chorro_wedge"; d=WORK/name
    write_case(name,"buoyantBoussinesqPimpleFoam",tend=30,dt=0.02,wint=2,dtmax=0.05,schemes_transient=True,nu=1e-3,turb_model="laminar",U0="(0 0 0)")
    # Chorro planar (slit) 2D-en-3D: dominio x 0..30, y -6..6, z 1 celda empty.
    # La entrada codificada activa solo |y|<0.5 (el resto de la cara izquierda es pared por U=0).
    L=30.
    w(d/"system/blockMeshDict", """
convertToMeters 1;
vertices (
 (0 -6 -0.01) (30 -6 -0.01) (30 6 -0.01) (0 6 -0.01)
 (0 -6 0.01) (30 -6 0.01) (30 6 0.01) (0 6 0.01)
);
blocks ( hex (0 1 2 3 4 5 6 7) (300 120 1) simpleGrading (1 1 1) );
edges ();
boundary (
 inlet { type patch; faces ((0 4 7 3)); }
 outlet { type patch; faces ((1 2 6 5)); }
 eje { type patch; faces ((0 1 5 4) (3 2 6 7)); }
 frente { type empty; faces ((0 3 2 1)); }
 detras { type empty; faces ((4 5 6 7)); }
);
mergePatchPairs ();
""")
    # NOTA: el inlet en cuña es toda la cara x=0 (altura ~0 hasta r=0.5 solo en la primera celda
    # en y por la geometria del bloque: el chorro real se define con inlet solo donde y<0.5 via codedFixedValue.
    U = """dimensions [0 1 -1 0 0 0 0];
internalField uniform (0 0 0);
boundaryField {
 inlet { type codedFixedValue; codedIncludes ( "write.H" ); name jetInlet; value uniform (0 0 0);
   code #{ const fvPatch& p = patch(); vectorField& U = *this;
     const scalarField& y = p.patch().Cf().component(vector::Y);
     forAll(U,i) U[i] = (fabs(y[i]) < 0.5) ? vector(1,0,0) : vector(0,0,0); #}; }
 outlet { type pressureInletOutletVelocity; value uniform (0 0 0); }
 eje { type slip; }
 exterior { type slip; }
 frente { type empty; }
 detras { type empty; }
}
"""
    w(d/"0/U", U)
    w(d/"0/p", "dimensions [0 2 -2 0 0 0 0];\ninternalField uniform 0;\nboundaryField { inlet { type zeroGradient; } outlet { type fixedValue; value uniform 0; } eje { type zeroGradient; } exterior { type zeroGradient; } frente { type empty; } detras { type empty; ; } }\n")
    w(d/"0/T", """dimensions [0 0 0 1 0 0 0];
internalField uniform 0;
boundaryField {
 inlet { type codedFixedValue; codedIncludes ( "write.H" ); name jetT; value uniform 0;
   code #{ const fvPatch& p = patch(); scalarField& T = *this;
     const scalarField& y = p.patch().Cf().component(vector::Y);
     forAll(T,i) T[i] = (fabs(y[i]) < 0.5) ? 1.0 : 0.0; #}; }
 outlet { type inletOutlet; inletValue uniform 0; value uniform 0; }
 eje { type zeroGradient; } exterior { type zeroGradient; }
 frente { type empty; } detras { type empty; }
}
""")
    # Boussinesq beta=0: constante en transportProperties extra
    w(d/"constant/transportProperties", TRANSPORT.format(nu=1e-3)+"\nbeta 0;\nT0 0;\nCp 1;\nkappa 1e-3;\n")
    # funciones: probes en eje
    probes = "probes { type probes; libs (fieldFunctionObjects); field (T); probeLocations (" + " ".join(f"({x} 0.01 0)" for x in range(1,26)) + "); executeControl writeTime; writeInterval 1; }"
    cd = (d/"system/controlDict").read_text() + "\nfunctions { " + probes + " }\n"
    w(d/"system/controlDict", cd)

# ---------------- Confinado ----------------
def confinado():
    name="confinado"; d=WORK/name
    write_case(name,"buoyantBoussinesqPimpleFoam",tend=25,dt=0.02,wint=2.5,dtmax=0.05,schemes_transient=True,nu=1e-3,turb_model="laminar",U0="(0 0 0)")
    w(d/"system/blockMeshDict", """
convertToMeters 1;
vertices ( (0 0 0) (10 0 0) (10 4 0) (0 4 0) (0 0 4) (10 0 4) (10 4 4) (0 4 4) );
blocks ( hex (0 1 2 3 4 5 6 7) (100 40 40) simpleGrading (1 1 1) );
edges ();
boundary (
 inlet { type patch; faces ((0 4 7 3)); }
 outlet { type patch; faces ((1 2 6 5)); }
 paredes { type wall; faces ((0 1 5 4) (3 7 6 2) (0 3 2 1) (4 5 6 7)); }
);
mergePatchPairs ();
""")
    U = """dimensions [0 1 -1 0 0 0 0];
internalField uniform (0 0 0);
boundaryField {
 inlet { type codedFixedValue; codedIncludes ( "write.H" ); name jetIn; value uniform (0 0 0);
   code #{ const fvPatch& p = patch(); vectorField& U = *this;
     const vectorField& C = p.patch().Cf();
     forAll(U,i) U[i] = (C[i].y()>1.5 && C[i].y()<2.5 && C[i].z()>1.5 && C[i].z()<2.5) ? vector(1,0,0) : vector(0,0,0); #}; }
 outlet { type pressureInletOutletVelocity; value uniform (0 0 0); }
 paredes { type noSlip; }
}
"""
    w(d/"0/U", U)
    w(d/"0/p", "dimensions [0 2 -2 0 0 0 0];\ninternalField uniform 0;\nboundaryField { inlet { type zeroGradient; } outlet { type fixedValue; value uniform 0; } paredes { type zeroGradient; ; } }\n")
    w(d/"0/T", """dimensions [0 0 0 1 0 0 0];
internalField uniform 0;
boundaryField {
 inlet { type codedFixedValue; codedIncludes ( "write.H" ); name jetT; value uniform 0;
   code #{ const fvPatch& p = patch(); scalarField& T = *this;
     const vectorField& C = p.patch().Cf();
     forAll(T,i) T[i] = (C[i].y()>1.5 && C[i].y()<2.5 && C[i].z()>1.5 && C[i].z()<2.5) ? 1.0 : 0.0; #}; }
 outlet { type inletOutlet; inletValue uniform 0; value uniform 0; }
 paredes { type zeroGradient; }
}
""")
    w(d/"constant/transportProperties", TRANSPORT.format(nu=1e-3)+"\nbeta 0;\nT0 0;\nCp 1;\nkappa 1e-3;\n")

if __name__=="__main__":
    which = sys.argv[1] if len(sys.argv)>1 else "all"
    if which in ("all","canal"): canal(); print("canal ok")
    if which in ("all","chorro"): chorro(); print("chorro ok")
    if which in ("all","confinado"): confinado(); print("confinado ok")
