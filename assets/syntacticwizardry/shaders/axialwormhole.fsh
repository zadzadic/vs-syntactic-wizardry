#version 330 core
in vec2 texcoord;
out vec4 outColor;
uniform float counter;
void main(){
 vec2 p=texcoord*2.0-1.0;
 float r=length(p);
 if(r>1.0)discard;
 float a=atan(p.y,p.x);
 float depth=-log(max(r,0.012));
 float spiral=0.5+0.5*sin(a*5.0+depth*9.0-counter*2.2);
 float rings=0.5+0.5*sin(depth*22.0-counter*3.0+sin(a*3.0));
 float filament=pow(spiral,5.0)*(0.35+0.65*rings);
 vec3 color=mix(vec3(0.012,0.008,0.045),vec3(0.23,0.12,0.55),filament);
 color+=vec3(0.22,0.40,0.85)*pow(spiral,16.0)*rings*0.65;
 color*=smoothstep(0.0,0.13,r);
 color+=vec3(0.12,0.18,0.40)*smoothstep(0.83,0.98,r);
 outColor=vec4(color,1.0);
}
