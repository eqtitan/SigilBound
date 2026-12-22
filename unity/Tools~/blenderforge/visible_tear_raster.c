#include <math.h>
// z-buffer rasterizer: verts screen-space (x,y,z) with per-corner colour (r,g,b). z smaller = closer.
void raster(int nf, const float* P, const float* C, int W, int H, float* zb, float* img){
  for(int f=0;f<nf;f++){
    const float*a=P+f*9,*b=a+3,*c=a+6; const float*ca=C+f*9,*cb=ca+3,*cc=ca+6;
    float minx=fminf(a[0],fminf(b[0],c[0])),maxx=fmaxf(a[0],fmaxf(b[0],c[0]));
    float miny=fminf(a[1],fminf(b[1],c[1])),maxy=fmaxf(a[1],fmaxf(b[1],c[1]));
    int x0=(int)floorf(minx),x1=(int)ceilf(maxx),y0=(int)floorf(miny),y1=(int)ceilf(maxy);
    if(x0<0)x0=0;if(y0<0)y0=0;if(x1>W-1)x1=W-1;if(y1>H-1)y1=H-1;
    float d=(b[0]-a[0])*(c[1]-a[1])-(c[0]-a[0])*(b[1]-a[1]); if(fabsf(d)<1e-12f)continue;
    for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){
      float px=x+.5f,py=y+.5f;
      float w1=((px-a[0])*(c[1]-a[1])-(c[0]-a[0])*(py-a[1]))/d;
      float w2=((b[0]-a[0])*(py-a[1])-(px-a[0])*(b[1]-a[1]))/d;
      float w0=1-w1-w2; if(w0<0||w1<0||w2<0)continue;
      float z=w0*a[2]+w1*b[2]+w2*c[2]; int i=y*W+x;
      if(z<zb[i]){zb[i]=z; for(int k=0;k<3;k++) img[i*3+k]=w0*ca[k]+w1*cb[k]+w2*cc[k];}
    }
  }
}
