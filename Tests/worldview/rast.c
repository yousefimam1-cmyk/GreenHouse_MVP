#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include <string.h>
typedef struct{float x,y,z;}V; static V sub(V a,V b){return (V){a.x-b.x,a.y-b.y,a.z-b.z};} static V cr(V a,V b){return (V){a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x};} static float dt(V a,V b){return a.x*b.x+a.y*b.y+a.z*b.z;} static V nm(V a){float l=sqrtf(dt(a,a))+1e-9f;return (V){a.x/l,a.y/l,a.z/l};}
int W=960,H=540; float *zb; unsigned char*px;
V eye,R,U,F; float foc;
static void tri(V*p,float*col){ // clip near
  V c[4];int n=0;V q[3];for(int i=0;i<3;i++){V d=sub(p[i],eye);q[i]=(V){dt(d,R),dt(d,U),dt(d,F)};}
  for(int i=0;i<3;i++){V a=q[i],b=q[(i+1)%3];int ia=a.z>0.1f,ib=b.z>0.1f;if(ia)c[n++]=a;if(ia!=ib){float t=(0.1f-a.z)/(b.z-a.z);c[n++]=(V){a.x+(b.x-a.x)*t,a.y+(b.y-a.y)*t,0.1f};}}
  for(int k=1;k+1<n;k++){V s[3]={c[0],c[k],c[k+1]};float X[3],Y[3],Z[3];for(int i=0;i<3;i++){X[i]=W/2+s[i].x/s[i].z*foc;Y[i]=H/2-s[i].y/s[i].z*foc;Z[i]=1/s[i].z;}
   float ar=(X[1]-X[0])*(Y[2]-Y[0])-(X[2]-X[0])*(Y[1]-Y[0]);if(fabsf(ar)<1e-6f)continue;
   int x0=fmaxf(0,floorf(fminf(X[0],fminf(X[1],X[2])))),x1=fminf(W-1,ceilf(fmaxf(X[0],fmaxf(X[1],X[2])))),y0=fmaxf(0,floorf(fminf(Y[0],fminf(Y[1],Y[2])))),y1=fminf(H-1,ceilf(fmaxf(Y[0],fmaxf(Y[1],Y[2]))));
   for(int y=y0;y<=y1;y++)for(int x=x0;x<=x1;x++){float a=((X[1]-x)*(Y[2]-y)-(X[2]-x)*(Y[1]-y))/ar,b=((X[2]-x)*(Y[0]-y)-(X[0]-x)*(Y[2]-y))/ar,g=1-a-b;if(a<0||b<0||g<0)continue;float z=a*Z[0]+b*Z[1]+g*Z[2];int i=y*W+x;if(z<=zb[i])continue;zb[i]=z;float d=1/z,fog=1-expf(-d*0.0006f);float sk[3]={.78f,.84f,.9f};for(int k2=0;k2<3;k2++){float v=col[k2]*(1-fog)+sk[k2]*fog;px[i*3+k2]=255*powf(v<0?0:v>1?1:v,0.4545f);}}}
}
int main(int c,char**v){ // rast mesh out ex ey ez tx ty tz fov backface [height.f32 ox oy oz yaw]
  eye=(V){atof(v[3]),atof(v[4]),atof(v[5])};V t={atof(v[6]),atof(v[7]),atof(v[8])};foc=H/2/tanf(atof(v[9])*0.0087266f);F=nm(sub(t,eye));R=nm(cr((V){0,1,0},F));U=cr(F,R);
  zb=calloc(W*H,4);px=malloc(W*H*3);for(int y=0;y<H;y++)for(int x=0;x<W;x++){float k=y/(float)H;px[(y*W+x)*3]=150+60*k;px[(y*W+x)*3+1]=185+35*k;px[(y*W+x)*3+2]=225+5*k;}
  V sun=nm((V){-0.45f,0.62f,0.55f});FILE*f;
  if(c>10){float ox=atof(v[11]),oy=atof(v[12]),oz=atof(v[13]),yaw=atof(v[14])*0.0174533f;int g=501;float*h=malloc(g*g*4);f=fopen(v[10],"rb");fread(h,4,g*g,f);fclose(f);unsigned char*m=NULL;int mn=1024;if(c>15){f=fopen(v[15],"rb");char l[64];for(int i=0;i<3;i++)fgets(l,64,f);m=malloc(mn*mn*3);fread(m,1,mn*mn*3,f);fclose(f);}
   float cs=cosf(-yaw),sn=sinf(-yaw);
   #define P(i,j) ({float wx=-2000+(i)*8-ox,wz=-2000+(j)*8-oz;(V){wx*cs+wz*sn,h[(j)*g+(i)]-oy-0.02f,-wx*sn+wz*cs};})
   for(int j=0;j+1<g;j++)for(int i=0;i+1<g;i++){V a=P(i,j),b=P(i,j+1),d=P(i+1,j+1),e=P(i+1,j);V n=nm(cr(sub(b,a),sub(e,a)));float l=0.35f+0.75f*fmaxf(0,dt(n,sun));float col[3]={.55f,.38f,.24f};if(m){int mx=(i+.5f)*8/4000*mn,my=mn-1-(int)((j+.5f)*8/4000*mn);for(int k=0;k<3;k++)col[k]=powf(m[(my*mn+mx)*3+k]/255.f,2.2f);}for(int k=0;k<3;k++)col[k]*=l;V t1[3]={a,b,d},t2[3]={a,d,e};tri(t1,col);tri(t2,col);}}
  f=fopen(v[1],"rb");long nt=0,back=0;if(f){int n;while(fread(&n,4,1,f)==1){float col[3];fread(col,4,3,f);for(int i=0;i<n;i++){V p[3];fread(p,4,9,f);V nn=nm(cr(sub(p[1],p[0]),sub(p[2],p[0])));if(dt(nn,sub(p[0],eye))>=0){back++;continue;}float l=0.32f+0.8f*fmaxf(0,dt(nn,sun))+0.1f*nn.y;float s[3];for(int k=0;k<3;k++)s[k]=powf(col[k],2.2f)*l;tri(p,s);nt++;}}fclose(f);}
  f=fopen(v[2],"wb");fprintf(f,"P6\n%d %d\n255\n",W,H);fwrite(px,1,W*H*3,f);fclose(f);return 0;}
