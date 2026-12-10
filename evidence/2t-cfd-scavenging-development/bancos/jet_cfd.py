"""Solver CFD FV/MAC 2D (axisimetrico o planar) para bancos de chorro y barrido simplificado.

Esquema: mallas staggered (Harlow-Welch), paso fraccionario con proyeccion de presion
(matriz factorizada una vez con splu), difusion explicita con viscosidad de Smagorinsky
(LES-lite), advecion upwind para el trazador. Incompresible, d=1, U=1 (adimensional).
NO es un solver de motor: es un banco de chorros verificable contra correlaciones.
Pendiente de validacion experimental propia; no presentar como medicion.
"""
import numpy as np
from scipy import sparse
from scipy.sparse.linalg import splu

class MACJet:
    def __init__(self, nx, nr, Lx, Lr, axisym=True, nu=1e-3, Cs=0.12, outlet_right=None, outlet_top=None):
        self.outlet_right = np.ones(nr,bool) if outlet_right is None else np.asarray(outlet_right,bool)
        self.outlet_top = np.zeros(nx,bool) if outlet_top is None else np.asarray(outlet_top,bool)
        self.nx, self.nr, self.Lx, self.Lr = nx, nr, Lx, Lr
        self.axisym = axisym; self.nu = nu; self.Cs = Cs
        self.dx = Lx/nx; self.dr = Lr/nr
        self.xc = (np.arange(nx)+0.5)*self.dx; self.rc = (np.arange(nr)+0.5)*self.dr
        self.xf = np.arange(nx+1)*self.dx; self.rf = np.arange(nr+1)*self.dr
        self.u = np.zeros((nx+1, nr))      # axial, caras x
        self.v = np.zeros((nx, nr+1))      # radial, caras r
        self.s = np.zeros((nx, nr))        # trazador en centros
        self.axisym_w = self.rf[1:] if axisym else np.ones(nr)
        self._build_poisson()

    # ---------- Poisson para la proyeccion ----------
    def _build_poisson(self):
        nx, nr, dx, dr = self.nx, self.nr, self.dx, self.dr
        # pesos de cara (area): eje: r_f; plano: 1. Volumen celda: r_c (eje) o 1
        def af(rf): return rf if self.axisym else 1.0
        def vol(rc): return rc if self.axisym else 1.0
        N = nx*nr; rows=[]; cols=[]; data=[]
        # laplaciano en centros: (1/V)[ A_e (pE-p)/dx^2 *dx*dr ... ] -> forma discreta de div(grad p)
        # div(grad p) = (1/(r_c dx dr)) [ r_e dr (pE-pC)/dx^2 dx - r_w dr (pC-pW)/dx^2 dx
        #                                 + dx (pN-pC)/dr^2 dr - dx (pC-pS)/dr^2 dr ]  (eje)
        # plano: terminos sin r.
        for i in range(nx):
            for j in range(nr):
                c = i*nr+j; rc = self.rc[j]; V = vol(rc)*dx*dr
                diag = 0.0
                # este/oeste (Neumann en contorno: sin flujo de correccion -> termino ausente)
                for di, rf_ in ((1, self.rf[j+1] if False else None),):
                    pass
                terms=[]
                if i+1<nx: terms.append(((i+1)*nr+j, af(self.rf[j])*0+ (self.rc[j] if self.axisym else 1.0)))  # placeholder replaced below
                rows.append(c); cols.append(c); data.append(0.0)  # se rellena con bucle claro debajo
        # Construccion explicita y legible (sustituye el placeholder)
        rows=[]; cols=[]; data=[]
        for i in range(nx):
            for j in range(nr):
                c=i*nr+j; rc=self.rc[j]
                coeff={}
                diag=0.0
                # axial: (pE-pC)/dx^2
                if i+1<nx: coeff[(i+1)*nr+j]=coeff.get((i+1)*nr+j,0)+1/dx**2; diag-=1/dx**2
                if i-1>=0: coeff[(i-1)*nr+j]=coeff.get((i-1)*nr+j,0)+1/dx**2; diag-=1/dx**2
                # radial: (1/r) d/dr (r dp/dr): cara norte r_{j+1}, sur r_j
                rn, rs = self.rf[j+1], self.rf[j]
                if self.axisym:
                    if j+1<nr: coeff[i*nr+j+1]=coeff.get(i*nr+j+1,0)+(rn/rc)/dr**2; diag-=(rn/rc)/dr**2
                    if j-1>=0: coeff[i*nr+j-1]=coeff.get(i*nr+j-1,0)+(rs/rc)/dr**2; diag-=(rs/rc)/dr**2
                    # j=0: cara sur en r=0 area cero -> sin termino (simetria)
                else:
                    if j+1<nr: coeff[i*nr+j+1]=coeff.get(i*nr+j+1,0)+1/dr**2; diag-=1/dr**2
                    if j-1>=0: coeff[i*nr+j-1]=coeff.get(i*nr+j-1,0)+1/dr**2; diag-=1/dr**2
                coeff[c]=coeff.get(c,0)+diag
                for cc,vv in coeff.items():
                    rows.append(c); cols.append(cc); data.append(vv)
        A=sparse.csc_matrix((data,(rows,cols)),shape=(N,N))
        # Dirichlet en centros de salida (i=nx-1) para permitir flujo neto: p=0 alli (aprox. presion de salida)
        # Se aplica remplazando renglones: modificamos RHS en solve via mascara.
        self._A=A; self._lu=splu(A.tocsc())
        self._out_mask=np.zeros(N,bool)
        for j in range(nr):
            if self.outlet_right[j]: self._out_mask[(nx-1)*nr+j]=True
        for i in range(nx):
            if self.outlet_top[i]: self._out_mask[i*nr+(nr-1)]=True

    def divergence(self):
        # div en centros [1/s]
        u=self.u; v=self.v; dx,dr=self.dx,self.dr
        dudx=(u[1:,:]-u[:-1,:])/dx
        if self.axisym:
            dvdr=(self.rf[1:][None,:]*v[:,1:]-self.rf[:-1][None,:]*v[:,:-1])/(self.rc[None,:]*dr)
        else:
            dvdr=(v[:,1:]-v[:,:-1])/dr
        return dudx+dvdr

    def project(self, dt):
        rhs=(self.divergence()/dt).ravel()
        # Dirichlet p=0 en salida: fija esos valores (sustitucion en RHS aproximada por penalizacion suave)
        # Metodo: resolver con filas de salida reemplazadas por identidad -> reconstruir RHS:
        # hacemos splu con matriz modificada la primera vez
        if not hasattr(self,'_lu_out'):
            A=self._A.tolil()
            for c in np.where(self._out_mask)[0]:
                A.rows[c]=[c]; A.data[c]=[1.0]
            self._lu_out=splu(A.tocsc())
        rhs[self._out_mask]=0.0
        phi=self._lu_out.solve(rhs).reshape(self.nx,self.nr)
        # u -= dt * dphi/dx en caras
        self.u[1:-1,:]-=dt*(phi[1:,:]-phi[:-1,:])/self.dx
        self.u[0,:]-=dt*(0-phi[0,:])/self.dx*0  # cara de entrada prescrita: sin correccion
        self.u[-1,:]=np.where(self.outlet_right,self.u[-2,:],0.0)
        self.v[:,1:-1]-=dt*(phi[:,1:]-phi[:,:-1])/self.dr
        self.v[:,0]=0.0; self.v[:,-1]=np.where(self.outlet_top,self.v[:,-2],0.0)
        return phi

    def step(self, dt, inlet_u=None, inlet_mask=None, inlet_s=1.0, walls_r=None, inlet_bottom=None, inlet_s_bottom=1.0):
        nx,nr,dx,dr=self.nx,self.nr,self.dx,self.dr
        u,v=self.u,self.v
        # viscosidad efectiva en centros (Smagorinsky)
        dudx=(u[1:,:]-u[:-1,:])/dx; dvdr=(v[:,1:]-v[:,:-1])/dr
        uc=0.5*(u[1:,:]+u[:-1,:]); vc=0.5*(v[:,1:]+v[:,:-1])
        dudr=np.zeros_like(uc); dvdx=np.zeros_like(vc)
        dudr[:,1:-1]=(uc[:,2:]-uc[:,:-2])/(2*dr); dvdx[1:-1,:]=(vc[2:,:]-vc[:-2,:])/(2*dx)
        S=np.sqrt(2*(dudx**2+dvdr**2)+(dudr+dvdx)**2)
        nu_eff=self.nu+(self.Cs*dx)**2*S
        # --- adveccion MUSCL-minmod (2o orden TVD) forma de flujo, arrays acolchados ---
        def mm(a,b): return np.where(a*b<=0,0.,np.where(np.abs(a)<np.abs(b),a,b))
        up=np.pad(u,2,mode='edge'); vp=np.pad(v,2,mode='edge')
        # momento axial en caras u[1:-1,:]: centros del CV = caras u, vecinos en padded ±1,±2
        ui=up[3:nx+2,2:nr+2]
        ue1=up[4:nx+3,2:nr+2]; uw1=up[2:nx+1,2:nr+2]; ue2=up[5:nx+4,2:nr+2]; uw2=up[1:nx,2:nr+2]
        Ue=0.5*(ui+ue1); Uw=0.5*(ui+uw1)
        Fe=np.where(Ue>=0,Ue*(ui+0.15*mm(ui-uw1,ue1-ui)),Ue*(ue1+0.15*mm(ue1-ue2,ui-ue1)))
        Fw=np.where(Uw>=0,Uw*(uw1+0.15*mm(uw1-uw2,ui-uw1)),Uw*(ui+0.15*mm(ui-ue1,uw1-ui)))
        Vn=0.5*(vp[2:nx+1,3:nr+3]+vp[3:nx+2,3:nr+3])
        Vs=0.5*(vp[2:nx+1,2:nr+2]+vp[3:nx+2,2:nr+2])
        un=np.pad(ui,((0,0),(0,1)),mode='edge')[:,1:]; us=np.pad(ui,((0,0),(1,0)),mode='edge')[:,:-1]
        un2=np.pad(ui,((0,0),(0,2)),mode='edge')[:,2:]; us2=np.pad(ui,((0,0),(2,0)),mode='edge')[:,:-2]
        Fn=np.where(Vn>=0,Vn*(ui+0.15*mm(ui-us,un-ui)),Vn*(un+0.15*mm(un-un2,ui-un)))
        Fs=np.where(Vs>=0,Vs*(us+0.15*mm(us-us2,ui-us)),Vs*(ui+0.15*mm(ui-un,us-ui)))
        adv=(Fe-Fw)/dx+(Fn-Fs)/dr
        nu_f=0.5*(nu_eff[:-1,:]+nu_eff[1:,:]) if nx>1 else nu_eff
        diff=np.zeros_like(ui)
        diff+=nu_f*((ue1-2*ui+uw1)/dx**2)
        diff[:,1:-1]+=nu_f[:,1:-1]*((ui[:,2:]-2*ui[:,1:-1]+ui[:,:-2])/dr**2)
        u[1:-1,:]+=dt*(-adv+diff)
        # --- momento radial en caras v[:,1:-1] ---
        v_int=v[:,1:-1]
        vj=vp[2:nx+2,3:nr+2]
        vn1=vp[2:nx+2,4:nr+3]; vs1=vp[2:nx+2,2:nr+1]
        vn2=vp[2:nx+2,5:nr+4]; vs2=vp[2:nx+2,1:nr]
        Vn2=0.5*(vj+vn1); Vs2=0.5*(vj+vs1)
        Fn2=np.where(Vn2>=0,Vn2*(vj+0.15*mm(vj-vs1,vn1-vj)),Vn2*(vn1+0.15*mm(vn1-vn2,vj-vn1)))
        Fs2=np.where(Vs2>=0,Vs2*(vs1+0.15*mm(vs1-vs2,vj-vs1)),Vs2*(vj+0.15*mm(vj-vn1,vs1-vj)))
        Ue2=0.5*(up[3:nx+3,2:nr+1]+up[3:nx+3,3:nr+2])
        Uw2=0.5*(up[2:nx+2,2:nr+1]+up[2:nx+2,3:nr+2])
        ve=np.pad(vj,((1,0),(0,0)),mode='edge')[:-1,:]; vw=np.pad(vj,((0,1),(0,0)),mode='edge')[1:,:]
        ve2=np.pad(vj,((2,0),(0,0)),mode='edge')[:-2,:]; vw2=np.pad(vj,((0,2),(0,0)),mode='edge')[2:,:]
        Fe2=np.where(Ue2>=0,Ue2*(vj+0.15*mm(vj-vw,ve-vj)),Ue2*(ve+0.15*mm(ve-ve2,vj-ve)))
        Fw2=np.where(Uw2>=0,Uw2*(vw+0.15*mm(vw-vw2,vj-vw)),Uw2*(vj+0.15*mm(vj-ve,vw-vj)))
        adv2=(Fe2-Fw2)/dx+(Fn2-Fs2)/dr
        nu_fv=0.5*(nu_eff[:,:-1]+nu_eff[:,1:])
        diff2=np.zeros_like(v_int)
        diff2[1:-1,:]+=nu_fv[1:-1,:]*((v_int[2:,:]-2*v_int[1:-1,:]+v_int[:-2,:])/dx**2)
        diff2[:,1:-1]+=nu_fv[:,1:-1]*((v_int[:,2:]-2*v_int[:,1:-1]+v_int[:,:-2])/dr**2)
        v[:,1:-1]+=dt*(-adv2+diff2)
        # --- condiciones de entrada (parche en x=0) ---
        if inlet_u is not None and inlet_mask is not None:
            u[0,inlet_mask]=inlet_u
        # resto de la cara de entrada: pared (u=0)
        if inlet_mask is not None: u[0,~inlet_mask]=0.0
        # proyeccion
        self.project(dt)
        if inlet_bottom is not None: self.v[:,0]=inlet_bottom
        # --- trazador upwind ---
        s=self.s
        # MUSCL para el trazador (misma limitacion minmod)
        sp=np.pad(s,2,mode='edge')
        Fx=np.zeros((nx+1,nr))
        sd=sp[2:-2,2:-2]
        sL=sd+0.15*mm(sd-sp[1:-3,2:-2], sp[3:-1,2:-2]-sd)
        sR=sp[3:-1,2:-2]+0.15*mm(sp[3:-1,2:-2]-sp[4:,2:-2], sd-sp[3:-1,2:-2])
        Fx[1:-1,:]=np.where(u[1:-1,:]>=0, u[1:-1,:]*sL[:-1,:], u[1:-1,:]*sR[1:,:])
        Fx[0,:]=u[0,:]*inlet_s; Fx[-1,:]=u[-1,:]*s[-1,:]
        Fy=np.zeros((nx,nr+1)); Fy[:,-1]=v[:,-1]*s[:,-1]; Fy[:,0]=v[:,0]*inlet_s_bottom
        sD=sd+0.15*mm(sd-sp[2:-2,1:-3], sp[2:-2,3:-1]-sd)
        sU=sp[2:-2,3:-1]+0.15*mm(sp[2:-2,3:-1]-sp[2:-2,4:], sd-sp[2:-2,3:-1])
        Fy[:,1:-1]=np.where(v[:,1:-1]>=0, v[:,1:-1]*sD[:,:-1], v[:,1:-1]*sU[:,1:])
        if self.axisym:
            ds=(Fx[1:,:]-Fx[:-1,:])/dx*0 + (Fx[1:,:]-Fx[:-1,:])/dx + (self.rf[1:][None,:]*Fy[:,1:]-self.rf[:-1][None,:]*Fy[:,:-1])/(self.rc[None,:]*dr)
        else:
            ds=(Fx[1:,:]-Fx[:-1,:])/dx+(Fy[:,1:]-Fy[:,:-1])/dr
        self.s=np.clip(s-dt*ds,0,1.2)
        if not np.isfinite(self.u).all():
            raise FloatingPointError("CFD blow-up: velocidades no finitas")
        return nu_eff

    def diagnostics(self):
        c=self.s; ax=np.where(c.max(axis=1)>0.01)[0]
        Lt=self.xc[ax.max()] if len(ax) else 0.0
        # masa de trazador (volumen axisimetrico ∝ r)
        w=self.rc if self.axisym else np.ones(self.nr)
        mt=float(np.sum(c*w[None,:]))
        # flujo de momento axial integrado en x
        uc=0.5*(self.u[1:,:]+self.u[:-1,:]); mom=np.sum(uc**2*w[None,:],axis=1)*self.dr
        return Lt, mt, mom
