"""Genera caso OpenFOAM del cilindro 3D (malla gmsh previa en la carpeta del caso).
Parametros: alpha_h (inclinacion sobre horizontal, deg), beta (deg), turb (laminar|kOmegaSST|kEpsilon),
tracer (both|A), tag. Uso: python gen_cylinder_case.py <tag> <alpha_h> <beta> <turb> <tracer>
Salida: E:\\Dino2-CFD\\work\\<tag> con system/constant/0 (sin malla: copiar polyMesh tras gmshToFoam).
"""
import math, pathlib, sys
WORK = pathlib.Path(r"E:\Dino2-CFD\work")
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from gen_cases_v2 import w, schemes, solutions, control, Ufield, Tfield, PFIELD, zero_scalar

tag=sys.argv[1]; ah=float(sys.argv[2]); beta=float(sys.argv[3]); turb=sys.argv[4]; tracer=sys.argv[5]
Ujet=6.0; Rb,H=0.07,0.11
V=math.pi*Rb*Rb*H; Aj=0.03*0.028; Q=2*Aj*Ujet*math.cos(math.radians(ah))*0+2*Aj*Ujet  # caudal axial al ducto
tend=1.2*V/Q
def jetdir(sgn):
    b=math.radians(beta); a=math.radians(ah)
    if sgn>0: hx,hy=-math.cos(b), math.sin(b)
    else: hx,hy=math.cos(b), math.sin(b)
    return (round(Ujet*hx*math.cos(a),4), round(Ujet*hy*math.cos(a),4), round(Ujet*math.sin(a),4))
dA=jetdir(1); dB=jetdir(-1)
print("dirs A,B:",dA,dB,"tend",round(tend,4))
d=WORK/tag
w(d/"system/controlDict", control("buoyantBoussinesqPimpleFoam", round(tend,4), 0.0002, 0.005, 0.001, extra="""
functions {
 volT { type volFieldValue; libs (fieldFunctionObjects); operation volIntegrate; fields (T); writeFields false; executeControl timeStep; writeInterval 10; }
 outPhi { type surfaceFieldValue; libs (fieldFunctionObjects); regionType patch; name escape; operation areaIntegrate; fields (phi); writeFields false; executeControl timeStep; writeInterval 10; }
 outPur { type surfaceFieldValue; libs (fieldFunctionObjects); regionType patch; name escape; operation weightedAverage; weightField phi; fields (T); writeFields false; executeControl timeStep; writeInterval 10; }
}
"""))
w(d/"system/fvSchemes", schemes(True))
w(d/"system/fvSolution", solutions(True))
w(d/"constant/transportProperties", "transportModel Newtonian;\nnu 1.5e-05;\nbeta 0;\nTRef 0;\nCp 1005;\nPr 0.71;\nPrt 0.85;\n")
if turb=="laminar":
    w(d/"constant/turbulenceProperties", "simulationType laminar;\n")
elif turb=="kOmegaSST":
    w(d/"constant/turbulenceProperties", "simulationType RAS;\nRASModel kOmegaSST;\nturbulence on;\nprintCoeffs on;\n")
else:
    w(d/"constant/turbulenceProperties", "simulationType RAS;\nRASModel kEpsilon;\nturbulence on;\nprintCoeffs on;\n")
w(d/"constant/g", "dimensions [0 1 -2 0 0 0 0];\nvalue (0 0 0);\n", cls="uniformDimensionedVectorField")
TA = 1 if tracer in ("both","A") else 0
TB = 1 if tracer=="both" else 0
w(d/"0/U", Ufield("(0 0 0)", [
    ("transferA","fixedValue",f"value uniform ({dA[0]} {dA[1]} {dA[2]});"),
    ("transferB","fixedValue",f"value uniform ({dB[0]} {dB[1]} {dB[2]});"),
    ("escape","pressureInletOutletVelocity","value uniform (0 0 0);"),
    ("paredes","noSlip","")]), cls="volVectorField")
w(d/"0/p_rgh", PFIELD % " transferA { type zeroGradient; } transferB { type zeroGradient; } escape { type fixedValue; value uniform 0; } paredes { type zeroGradient; }", cls="volScalarField")
w(d/"0/T", Tfield("0", [
    ("transferA","fixedValue",f"value uniform {TA};"),
    ("transferB","fixedValue",f"value uniform {TB};"),
    ("escape","inletOutlet","inletValue uniform 0; value uniform 0;"),
    ("paredes","zeroGradient","")]), cls="volScalarField")
zp=[("transferA","zeroGradient",""),("transferB","zeroGradient",""),("escape","zeroGradient",""),("paredes","zeroGradient","")]
w(d/"0/alphat", zero_scalar(zp), cls="volScalarField")
w(d/"0/nut", zero_scalar(zp), cls="volScalarField")
if turb!="laminar":
    w(d/"0/k", "dimensions [0 2 -2 0 0 0 0];\ninternalField uniform 0.01;\nboundaryField { transferA { type turbulentIntensityKineticEnergyInlet; intensity 0.05; value uniform 0.01; } transferB { type turbulentIntensityKineticEnergyInlet; intensity 0.05; value uniform 0.01; } escape { type inletOutlet; inletValue uniform 0.01; value uniform 0.01; } paredes { type kqRWallFunction; value uniform 0.01; } }\n", cls="volScalarField")
    if turb=="kOmegaSST":
        w(d/"0/omega", "dimensions [0 0 -1 0 0 0 0];\ninternalField uniform 10;\nboundaryField { transferA { type turbulentMixingLengthFrequencyInlet; mixingLength 0.01; value uniform 10; } transferB { type turbulentMixingLengthFrequencyInlet; mixingLength 0.01; value uniform 10; } escape { type inletOutlet; inletValue uniform 10; value uniform 10; } paredes { type omegaWallFunction; value uniform 10; } }\n", cls="volScalarField")
    else:
        w(d/"0/epsilon", "dimensions [0 2 -3 0 0 0 0];\ninternalField uniform 0.1;\nboundaryField { transferA { type turbulentIntensityKineticEnergyInlet; intensity 0.05; value uniform 0.1; } transferB { type turbulentIntensityKineticEnergyInlet; intensity 0.05; value uniform 0.1; } escape { type inletOutlet; inletValue uniform 0.1; value uniform 0.1; } paredes { type epsilonWallFunction; value uniform 0.1; } }\n", cls="volScalarField")
print("caso escrito:", d)
