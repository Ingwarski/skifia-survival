shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled;

uniform float breeze_s;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float d = distance(CAMERA_POSITION_WORLD.xz, origin.xz);
	if (COLOR.a > 0.25) {
		float gust = sin(dot(origin.xz, vec2(0.53, 0.32)) + breeze_s * 1.82);
		VERTEX += transpose(mat3(MODEL_MATRIX)) * vec3(1.0, 0.0, 0.33) * gust * 0.26 * max(VERTEX.y, 0.0);
	}
	VERTEX *= 1.0 - smoothstep(14.0, 23.0, d);
}

void fragment() {
	ALBEDO = COLOR.a > 0.8 ? vec3(0.93, 0.63, 0.11) : COLOR.rgb;
	ROUGHNESS = 0.96;
}
