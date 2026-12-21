#version 330 core
layout(location=0) in vec3 vertexPosition;
layout(location=1) in vec2 uv;
uniform mat4 projectionMatrix;
uniform mat4 modelViewMatrix;
out vec2 texcoord;
void main(){texcoord=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(vertexPosition,1.0);}
