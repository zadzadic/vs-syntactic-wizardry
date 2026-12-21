#version 330 core
in vec2 texcoord;
uniform float pulse;
out vec4 outColor;
void main(){
 float r=length(texcoord*2.0-1.0);
 float core=1.0-smoothstep(0.20,0.44,r);
 float halo=exp(-6.0*r*r)*(1.0-smoothstep(0.65,1.0,r));
 float alpha=clamp(core*0.94+halo*(0.30+0.12*pulse),0.0,1.0);
 if(alpha<0.003)discard;
 vec3 color=mix(vec3(1.0,0.76,0.38),vec3(1.0,0.98,0.87),core);
 outColor=vec4(color,alpha);
}
