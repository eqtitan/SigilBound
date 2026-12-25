#include <math.h>
void ras(const double*uv,const int*F,int nf,int W,int H,int*tid,float*b){for(int t=0;t<nf;t++){const double*p=uv+2*F[3*t],*q=uv+2*F[3*t+1],*r=uv+2*F[3*t+2];
double d=(q[0]-p[0])*(r[1]-p[1])-(r[0]-p[0])*(q[1]-p[1]);if(fabs(d)<1e-12)continue;
int x0=floor(fmin(p[0],fmin(q[0],r[0])))-1,x1=ceil(fmax(p[0],fmax(q[0],r[0])))+1,y0=floor(fmin(p[1],fmin(q[1],r[1])))-1,y1=ceil(fmax(p[1],fmax(q[1],r[1])))+1;
if(x0<0)x0=0;if(y0<0)y0=0;if(x1>=W)x1=W-1;if(y1>=H)y1=H-1;double e=.0005;
for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){double X=x+.5-p[0],Y=y+.5-p[1];double u=(X*(r[1]-p[1])-(r[0]-p[0])*Y)/d,v=((q[0]-p[0])*Y-X*(q[1]-p[1]))/d;if(u>=-e&&v>=-e&&u+v<=1+e){int i=y*W+x;tid[i]=t;b[2*i]=u;b[2*i+1]=v;}}}}
