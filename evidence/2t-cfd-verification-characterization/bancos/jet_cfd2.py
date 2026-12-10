"""Solver CFD v2: MAC 2D (axisimetrico/planar) con correcciones de auditoria.

Correcciones vs v1 (evidence/2t-cfd-scavenging-development/bancos/jet_cfd.py):
1. Adveccion en forma de flujo CONSERVATIVA axisimetrica: flujos radiales ponderados
   por r_f y divididos por r_c (antes: terminos planares en modo axisimetrico = error O(1) en el eje).
2. Difusion en forma de flujo axisimetrica para u y v + termino -nu*v/r^2 en momento radial.
3. Trazador SIN clip silencioso: se contabiliza la masa recortada (self.clip_mass) y hay
   ledger de flujos (in/out por las caras del esquema). Difusion escalar fisica (nu_eff + Dmol).
4. Fuerza volumica fx opcional (bancos canonicos tipo Poiseuille).
5. Sugerencia de dt estable (CFL + difusion) en suggest_dt().
Resto igual: proyeccion Poisson factorizada (splu), Smagorinsky, MUSCL-minmod blend 0.15.
"""
import numpy as np
from scipy import sparse
from scipy.sparse.linalg import splu

class MACJet2:
    def __init__(self, nx, nr, Lx, Lr, axisym=True, nu=1e-3, Cs=0.12, Dmol=0.0,
                 outlet_right=None, outlet_top=None):
        self.outlet_right = np.ones(nr,bool) if outlet_right is None else np.asarray(outlet_right,bool)
        self.outlet_top = np.zeros(nx,bool) if outlet_top is None else np.asarray(outlet_top,bool)
        self.nx, self.nr, self.Lx, self.Lr = nx, nr, Lx, Lr
        self.axisym = axisym; self.nu = nu; self.Cs = Cs; self.Dmol = Dmol
        self.dx = Lx/nx; self.dr = Lr/nr
        self.xc = (np.arange(nx)+0.5)*self.dx; self.rc = (np.arange(nr)+0.5)*self.dr
        self.xf = np.arange(nx+1)*self.dx; self.rf = np.arange(nr+1)*self.dr
        self.u = np.zeros((nx+1, nr)); self.v = np.zeros((nx, nr+1)); self.s = np.zeros((nx, nr))
        self.s2 = np.zeros((nx, nr))  # segundo trazador (p.ej. edad del fluido)
        self.clip_mass = 0.0; self.ledger_in = 0.0; self.ledger_out = 0.0
        self._build_poisson()

    def _w(self, jfaces):  # peso de cara radial para un array de caras j=0..nr
        return self.rf if self.axisym else np.ones(self.nr+1)

    def _build_poisson(self):
        nx, nr, dx, dr = self.nx, self.nr, self.dx, self.dr
        N = nx*nr; rows=[]; cols=[]; data=[]
        for i in range(nx):
            for j in range(nr):
                c=i*nr+j; rc=self.rc[j]; coeff={}; diag=0.0
                if i+1<nx: coeff[(i+1)*nr+j]=coeff.get((i+1)*nr+j,0)+1/dx**2; diag-=1/dx**2
                if i-1>=0: coeff[(i-1)*nr+j]=coeff.get((i-1)*nr+j,0)+1/dx**2; diag-=1/dx**2
                rn, rs = self.rf[j+1], self.rf[j]
                if self.axisym:
                    if j+1<nr: coeff[i*nr+j+1]=coeff.get(i*nr+j+1,0)+(rn/rc)/dr**2; diag-=(rn/rc)/dr**2
                    if j-1>=0: coeff[i*nr+j-1]=coeff.get(i*nr+j-1,0)+(rs/rc)/dr**2; diag-=(rs/rc)/dr**2
                else:
                    if j+1<nr: coeff[i*nr+j+1]=coeff.get(i*nr+j+1,0)+1/dr**2; diag-=1/dr**2
                    if j-1>=0: coeff[i*nr+j-1]=coeff.get(i*nr+j-1,0)+1/dr**2; diag-=1/dr**2
                coeff[c]=coeff.get(c,0)+diag
                for cc,vv in coeff.items(): rows.append(c); cols.append(cc); data.append(vv)
        self._A=sparse.csc_matrix((data,(rows,cols)),shape=(N,N))
        self._out_mask=np.zeros(N,bool)
        for j in range(nr):
            if self.outlet_right[j]: self._out_mask[(nx-1)*nr+j]=True
        for i in range(nx):
            if self.outlet_top[i]: self._out_mask[i*nr+(nr-1)]=True
        A=self._A.tolil()
        for c in np.where(self._out_mask)[0]: A.rows[c]=[c]; A.data[c]=[1.0]
        self._lu_out=splu(A.tocsc())

    def divergence(self):
        dudx=(self.u[1:,:]-self.u[:-1,:])/self.dx
        if self.axisym:
            dvdr=(self.rf[1:][None,:]*self.v[:,1:]-self.rf[:-1][None,:]*self.v[:,:-1])/(self.rc[None,:]*self.dr)
        else:
            dvdr=(self.v[:,1:]-self.v[:,:-1])/self.dr
        return dudx+dvdr

    def project(self, dt):
        rhs=(self.divergence()/dt).ravel(); rhs[self._out_mask]=0.0
        phi=self._lu_out.solve(rhs).reshape(self.nx,self.nr)
        self.u[1:-1,:]-=dt*(phi[1:,:]-phi[:-1,:])/self.dx
        self.u[-1,:]=np.where(self.outlet_right,self.u[-2,:],0.0)
        self.v[:,1:-1]-=dt*(phi[:,1:]-phi[:,:-1])/self.dr
        self.v[:,0]=0.0; self.v[:,-1]=np.where(self.outlet_top,self.v[:,-2],0.0)
        return phi

    def suggest_dt(self, nu_eff_max=None):
        U=np.max(np.abs(self.u))+np.max(np.abs(self.v))+1e-12
        cfl=0.4*min(self.dx,self.dr)/U
        nu=nu_eff_max if nu_eff_max is not None else self.nu+self.Dmol
        dif=0.2*min(self.dx,self.dr)**2/max(nu,1e-12)
        return min(cfl,dif)

    def step(self, dt, inlet_u=None, inlet_mask=None, inlet_s=1.0, inlet_bottom=None,
             inlet_s_bottom=1.0, fx=0.0, inlet_s2=0.0, inlet_s2_bottom=0.0, age_source=0.0):
        nx,nr,dx,dr=self.nx,self.nr,self.dx,self.dr
        u,v=self.u,self.v
        def mm(a,b): return np.where(a*b<=0,0.,np.where(np.abs(a)<np.abs(b),a,b))
        # --- viscosidad efectiva (Smagorinsky) en centros ---
        dudx=(u[1:,:]-u[:-1,:])/dx; dvdr=(v[:,1:]-v[:,:-1])/dr
        uc=0.5*(u[1:,:]+u[:-1,:]); vc=0.5*(v[:,1:]+v[:,:-1])
        dudr=np.zeros_like(uc); dvdx=np.zeros_like(vc)
        dudr[:,1:-1]=(uc[:,2:]-uc[:,:-2])/(2*dr); dvdx[1:-1,:]=(vc[2:,:]-vc[:-2,:])/(2*dx)
        S=np.sqrt(2*(dudx**2+dvdr**2)+(dudr+dvdx)**2)
        nu_eff=self.nu+(self.Cs*dx)**2*S
        # acolchado radial de u: eje axisimetrico simetrico (+), pared planar no-slip (-, espejo)
        def pad_u(arr):
            ap=np.pad(arr,((2,2),(0,0)),mode='edge')
            ap[:2,:]= (arr[:1,:][::-1]*1.0) if self.axisym else (-arr[:2,:][::-1])
            # filas fantasma inferiores (2): orden [ghost2, ghost1] = [s*arr[1], s*arr[0]]
            ap[0,:]= (arr[1,:] if self.axisym else -arr[1,:]); ap[1,:]= (arr[0,:] if self.axisym else -arr[0,:])
            ap[-2,:]= (-arr[-1,:] if not self.axisym else arr[-1,:]); ap[-1,:]= (-arr[-2,:] if not self.axisym else arr[-2,:])
            ap=np.pad(ap,((0,0),(2,2)),mode='edge')
            return ap
        up=pad_u(u); vp=np.pad(v,2,mode='edge')
        # pesos radiales: caras del CV de u (centrado en j): norte r_{j+1}, sur r_j; volumen r_c_j
        if self.axisym:
            wn=self.rf[1:]; ws=self.rf[:-1]; wc=self.rc
        else:
            wn=np.ones(nr); ws=np.ones(nr); wc=np.ones(nr)
        # ===== momento axial =====
        ui=up[3:nx+2,2:nr+2]
        ue1=up[4:nx+3,2:nr+2]; uw1=up[2:nx+1,2:nr+2]; ue2=up[5:nx+4,2:nr+2]; uw2=up[1:nx,2:nr+2]
        Ue=0.5*(ui+ue1); Uw=0.5*(ui+uw1)
        Fe=np.where(Ue>=0,Ue*(ui+0.15*mm(ui-uw1,ue1-ui)),Ue*(ue1+0.15*mm(ue1-ue2,ui-ue1)))
        Fw=np.where(Uw>=0,Uw*(uw1+0.15*mm(uw1-uw2,ui-uw1)),Uw*(ui+0.15*mm(ui-ue1,uw1-ui)))
        Vn=0.5*(vp[2:nx+1,3:nr+3]+vp[3:nx+2,3:nr+3]); Vs=0.5*(vp[2:nx+1,2:nr+2]+vp[3:nx+2,2:nr+2])
        un=np.pad(ui,((0,0),(0,1)),mode='edge')[:,1:]; us=np.pad(ui,((0,0),(1,0)),mode='edge')[:,:-1]
        un2=np.pad(ui,((0,0),(0,2)),mode='edge')[:,2:]; us2=np.pad(ui,((0,0),(2,0)),mode='edge')[:,:-2]
        Fn=np.where(Vn>=0,Vn*(ui+0.15*mm(ui-us,un-ui)),Vn*(un+0.15*mm(un-un2,ui-un)))
        Fs=np.where(Vs>=0,Vs*(us+0.15*mm(us-us2,ui-us)),Vs*(ui+0.15*mm(ui-un,us-ui)))
        adv=(Fe-Fw)/dx + (wn[None,:]*Fn-ws[None,:]*Fs)/(wc[None,:]*dr)
        nu_f=0.5*(nu_eff[:-1,:]+nu_eff[1:,:])
        diff=nu_f*((ue1-2*ui+uw1)/dx**2)
        # difusion radial forma de flujo: (1/r_c) d/dr (r nu du/dr), nu en caras r
        nu_r=np.zeros((nx,nr+1))
        nu_r[:,1:-1]=0.5*(nu_eff[:,:-1]+nu_eff[:,1:]); nu_r[:,0]=nu_eff[:,0]; nu_r[:,-1]=nu_eff[:,-1]
        ucf=0.5*(u[1:,:]+u[:-1,:])  # u en centros (para gradiente radial en caras r del CV-u approx por filas)
        dudr_f=np.zeros((nx,nr+1)); dudr_f[:,1:-1]=(uc[:,1:]-uc[:,:-1])/dr
        if not self.axisym:
            dudr_f[:,0]=2*uc[:,0]/dr; dudr_f[:,-1]=-2*uc[:,-1]/dr  # pared no-slip (espejo)
        flux_r=nu_r*dudr_f
        # flujo radial para CV centrado en cara-u j: caras r_{j+1}, r_j de la fila promedio en x
        fr=0.5*(flux_r[:-1,:]+flux_r[1:,:]) if nx>1 else flux_r
        # termino radial sobre ui: (r_{j+1}F_{j+1}-r_j F_j)/(r_c dr)
        Fd=fr  # (nx-1,nr+1): filas de caras-u interiores, caras radiales j=0..nr
        # fr indices: fr[k, face] con k=0..nx-2 corresponde a caras u[1..nx-1]; Fd usa caras j y j+1
        rn_f=self.rf[1:]; rs_f=self.rf[:-1]
        if self.axisym:
            dterm=(rn_f[None,:]*Fd[:,1:]-rs_f[None,:]*Fd[:,:-1])/(wc[None,:]*dr)
        else:
            dterm=(Fd[:,1:]-Fd[:,:-1])/dr
        diff+=dterm
        diff_p=np.zeros_like(u); diff_p[1:-1,:]=diff
        u[1:-1,:]+=dt*(-adv+diff_p[1:-1,:]+fx)
        # ===== momento radial =====
        v_int=v[:,1:-1]
        vj=vp[2:nx+2,3:nr+2]
        vn1=vp[2:nx+2,4:nr+3]; vs1=vp[2:nx+2,2:nr+1]; vn2=vp[2:nx+2,5:nr+4]; vs2=vp[2:nx+2,1:nr]
        # pesos para CV centrado en cara-v (j=1..nr-1): volumen ~ r_{cara}; caras del CV en r_{j±1/2} aprox por r_c vecinas
        wv_c=self.rf[1:-1] if self.axisym else np.ones(nr-1)
        wv_n=self.rc[1:] if self.axisym else np.ones(nr-1)
        wv_s=self.rc[:-1] if self.axisym else np.ones(nr-1)
        Vn2=0.5*(vj+vn1); Vs2=0.5*(vj+vs1)
        Fn2=np.where(Vn2>=0,Vn2*(vj+0.15*mm(vj-vs1,vn1-vj)),Vn2*(vn1+0.15*mm(vn1-vn2,vj-vn1)))
        Fs2=np.where(Vs2>=0,Vs2*(vs1+0.15*mm(vs1-vs2,vj-vs1)),Vs2*(vj+0.15*mm(vj-vn1,vs1-vj)))
        Ue2=0.5*(up[3:nx+3,2:nr+1]+up[3:nx+3,3:nr+2]); Uw2=0.5*(up[2:nx+2,2:nr+1]+up[2:nx+2,3:nr+2])
        ve=np.pad(vj,((1,0),(0,0)),mode='edge')[:-1,:]; vw=np.pad(vj,((0,1),(0,0)),mode='edge')[1:,:]
        ve2=np.pad(vj,((2,0),(0,0)),mode='edge')[:-2,:]; vw2=np.pad(vj,((0,2),(0,0)),mode='edge')[2:,:]
        Fe2=np.where(Ue2>=0,Ue2*(vj+0.15*mm(vj-vw,ve-vj)),Ue2*(ve+0.5*0+0.15*mm(ve-ve2,vj-ve)))
        Fw2=np.where(Uw2>=0,Uw2*(vw+0.15*mm(vw-vw2,vj-vw)),Uw2*(vj+0.15*mm(vj-ve,vw-vj)))
        adv2=(Fe2-Fw2)/dx + (wv_n[None,:]*Fn2-wv_s[None,:]*Fs2)/(wv_c[None,:]*dr)
        nu_fv=0.5*(nu_eff[:,:-1]+nu_eff[:,1:])
        diff2=np.zeros_like(v_int)
        diff2[1:-1,:]+=nu_fv[1:-1,:]*((v_int[2:,:]-2*v_int[1:-1,:]+v_int[:-2,:])/dx**2)
        # radial forma de flujo para v: (1/r_f) d/dr(r_f nu dv/dr) en caras interiores
        vcen=0.5*(v[:,1:]+v[:,:-1])
        g_r=np.zeros((nx,nr+1)); g_r[:,1:-1]=(vcen[:,1:]-vcen[:,:-1])/dr
        nu_rv=np.zeros((nx,nr+1)); nu_rv[:,1:-1]=0.5*(nu_eff[:,:-1]+nu_eff[:,1:]); nu_rv[:,0]=nu_eff[:,0]; nu_rv[:,-1]=nu_eff[:,-1]
        Fv=nu_rv*g_r
        if self.axisym:
            rf_int=self.rf[1:-1]
            diff2+=(rf_int[None,:]*0 + (self.rc[1:][None,:]*Fv[:,2:]-self.rc[:-1][None,:]*Fv[:,1:-1])/(rf_int[None,:]*dr))
            diff2-=nu_fv*v_int/(rf_int[None,:]**2)  # -nu v/r^2
        else:
            diff2+=(Fv[:,2:]-Fv[:,1:-1])/dr
        v[:,1:-1]=v_int+dt*(-adv2+diff2)
        if inlet_u is not None and inlet_mask is not None: u[0,inlet_mask]=inlet_u
        if inlet_mask is not None: u[0,~inlet_mask]=0.0
        self.project(dt)
        if inlet_bottom is not None: self.v[:,0]=inlet_bottom
        # ===== trazadores conservativos (sin clip silencioso; ledger por caras) =====
        def transport(f, ival, ival_b):
            sp=np.pad(f,2,mode='edge'); sd=sp[2:-2,2:-2]
            sL=sd+0.15*mm(sd-sp[1:-3,2:-2], sp[3:-1,2:-2]-sd)
            sR=sp[3:-1,2:-2]+0.15*mm(sp[3:-1,2:-2]-sp[4:,2:-2], sd-sp[3:-1,2:-2])
            Fx=np.zeros((nx+1,nr))
            Fx[1:-1,:]=np.where(u[1:-1,:]>=0, u[1:-1,:]*sL[:-1,:], u[1:-1,:]*sR[1:,:])
            Fx[0,:]=u[0,:]*ival; Fx[-1,:]=u[-1,:]*f[-1,:]
            sD=sd+0.15*mm(sd-sp[2:-2,1:-3], sp[2:-2,3:-1]-sd)
            sU=sp[2:-2,3:-1]+0.15*mm(sp[2:-2,3:-1]-sp[2:-2,4:], sd-sp[2:-2,3:-1])
            Fy=np.zeros((nx,nr+1)); Fy[:,-1]=v[:,-1]*f[:,-1]; Fy[:,0]=v[:,0]*ival_b
            Fy[:,1:-1]=np.where(v[:,1:-1]>=0, v[:,1:-1]*sD[:,:-1], v[:,1:-1]*sU[:,1:])
            Dx=np.zeros((nx+1,nr)); Dx[1:-1,:]=(0.5*(nu_eff[:-1,:]+nu_eff[1:,:])+self.Dmol)*(f[1:,:]-f[:-1,:])/dx
            Dy=np.zeros((nx,nr+1)); Dy[:,1:-1]=((0.5*(nu_eff[:,:-1]+nu_eff[:,1:])+self.Dmol)*(f[:,1:]-f[:,:-1])/dr)
            FxT=Fx-Dx; FyT=Fy-Dy
            ds=(FxT[1:,:]-FxT[:-1,:])/dx
            if self.axisym:
                ds=ds+(self.rf[1:][None,:]*FyT[:,1:]-self.rf[:-1][None,:]*FyT[:,:-1])/(self.rc[None,:]*dr)
            else:
                ds=ds+(FyT[:,1:]-FyT[:,:-1])/dr
            return f-dt*ds, FxT, FyT
        wcell=self.rc if self.axisym else np.ones(nr)
        s_new, Fx_tot, Fy_tot = transport(self.s, inlet_s, inlet_s_bottom)
        self.ledger_in += dt*(float(np.sum(Fx_tot[0,:]*wcell))*dr + float(np.sum(Fy_tot[:,0]))*dx)
        self.ledger_out += dt*(float(np.sum(Fx_tot[-1,:]*wcell))*dr + float(np.sum(Fy_tot[:,-1]))*dx*(self.Lr if self.axisym else 1.0))
        s_clip=np.clip(s_new,0,1.05)
        self.clip_mass += float(np.sum((s_clip-s_new)*wcell[None,:]))*dx*dr
        self.s=s_clip
        if age_source!=0.0 or np.any(self.s2):
            s2_new,_,_=transport(self.s2, inlet_s2, inlet_s2_bottom)
            self.s2=np.clip(s2_new+dt*age_source,0,1e9)
        if not np.isfinite(self.u).all():
            raise FloatingPointError("CFD blow-up: velocidades no finitas")
        return nu_eff

    def tracer_mass(self):
        w=self.rc if self.axisym else np.ones(self.nr)
        return float(np.sum(self.s*w[None,:]))*self.dx*self.dr

    def diagnostics(self):
        c=self.s; ax=np.where(c.max(axis=1)>0.01)[0]
        Lt=self.xc[ax.max()] if len(ax) else 0.0
        return Lt, self.tracer_mass(), self.clip_mass

    def balance_residual(self):
        # entrada - salida - clip debe igualar el inventario (malla axisim: volumen 2pi r dr dx; ledger usa pesos r sin 2pi -> consistente)
        return self.ledger_in-self.ledger_out+self.clip_mass-self.tracer_mass()
