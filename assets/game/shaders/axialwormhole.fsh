#version 330 core
in vec2 texcoord;
out vec4 outColor;
uniform float counter;
uniform sampler2D primaryFb;
uniform vec2 invFrameSize;
void main(){
 vec2 p=texcoord*2.0-1.0;
 float r=length(p);
 if(r>1.0)discard;
 float a=atan(p.y,p.x);
 float spiral=sin(5.0*a-9.0*log(max(r,0.025))-counter*2.0);
 float edge=1.0-smoothstep(0.82,1.0,r);
 vec2 tangent=vec2(-p.y,p.x);
 vec2 offset=(tangent*(0.6+0.4*spiral)-p*0.25)*edge*0.018;
 vec2 screen=gl_FragCoord.xy*invFrameSize;
 vec3 scene=texture(primaryFb,clamp(screen+offset,vec2(0.0),vec2(1.0))).rgb;
 float ridge=pow(0.5+0.5*spiral,8.0)*edge;
 scene=mix(scene,scene*vec3(0.65,0.78,1.1)+vec3(0.03,0.02,0.08),0.35*edge);
 scene+=ridge*vec3(0.06,0.09,0.19);
 scene*=mix(0.35,1.0,smoothstep(0.0,0.18,r));
 outColor=vec4(scene,1.0);
}