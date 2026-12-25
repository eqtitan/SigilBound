#include <math.h>
#define B(op) double d=(q[0]-p[0])*(r[1]-p[1])-(r[0]-p[0])*(q[1]-p[1]);if(op)continue;\
int x0=floor(fmin(p[0],fmin(q[0],r[0])))-1,x1=ceil(fmax(p[0],fmax(q[0],r[0])))+1,y0=floor(fmin(p[1],fmin(q[1],r[1])))-1,y1=ceil(fmax(p[1],fmax(q[1],r[1])))+1;\
if(x0<0)x0=0;if(y0<0)y0=0;if(x1>=W)x1=W-1;if(y1>=H)y1=H-1;for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){double X=x+.5-p[0],Y=y+.5-p[1];double u=(X*(r[1]-p[1])-(r[0]-p[0])*Y)/d,v=((q[0]-p[0])*Y-X*(q[1]-p[1]))/d;int i=y*W+x;
void uras(const double*uv,const int*F,int nf,int W,int H,int*tid,float*b){for(int t=0;t<nf;t++){const double*p=uv+2*F[3*t],*q=uv+2*F[3*t+1],*r=uv+2*F[3*t+2];
B(fabs(d)<1e-12) if(u>=-5e-4&&v>=-5e-4&&u+v<=1.0005){tid[i]=t;b[2*i]=u;b[2*i+1]=v;}}}}
void zras(const double*V,const int*F,int nf,int W,int H,int*tid,float*z,float*b){for(int t=0;t<nf;t++){const double*p=V+3*F[3*t],*q=V+3*F[3*t+1],*r=V+3*F[3*t+2];
B(d<1e-9) if(u>=-1e-6&&v>=-1e-6&&u+v<=1.000001){float k=p[2]*(1-u-v)+q[2]*u+r[2]*v;if(k>z[i]){z[i]=k;tid[i]=t;b[2*i]=u;b[2*i+1]=v;}}}}}
