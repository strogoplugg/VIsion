sampler2D backdrop:register(s0);
float2 size:register(c0);
float4 main(float2 uv:TEXCOORD):COLOR{
 float2 p=(uv-.5)*size;
 float radius=min(size.x,size.y)*.5;
 float2 axis=max(0,size*.5-radius);
 float2 delta=p-clamp(p,-axis,axis);
 float raw=dot(delta,delta)/(radius*radius); float r2=saturate(raw);
 float edge=r2*r2*r2*r2;
 float2 offset=delta/size*(.34*edge+.018);
 float4 col=tex2D(backdrop,uv-offset);
 float light=dot(delta,float2(-.63,-.78))/radius;
 float shine=edge*edge*(.16+.74*light*light);
 return (col*(1-shine)+shine)*saturate((1-raw)*radius*.6);
}