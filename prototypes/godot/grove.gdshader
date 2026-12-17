shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

varying vec3 local;
varying float material_id;

uniform float seconds;

void vertex() {
	local = VERTEX;
	material_id = COLOR.a;
	if (material_id > 0.5) {
		// A shared air current, with a second travelling ripple on the tips.
		vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		float phase = dot(world.xz, vec2(0.34, 0.21)) + seconds * 1.4;
		float gust = sin(phase) + 0.29 * sin(phase * 2.56 + world.y * 1.6);
		float bend = smoothstep(0.14, 2.45, length(VERTEX.xz)) * 0.068;
		VERTEX += transpose(mat3(MODEL_MATRIX)) * vec3(1.0, 0.18, 0.35) * bend * gust;
	}
}

float speck(vec2 cell) {
	vec3 p = fract(cell.xyx * vec3(0.1031, 0.11369, 0.13787));
	p += dot(p, p.yzx + 19.19);
	return fract((p.x + p.y) * p.z);
}

float grain(vec2 p) {
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	vec2 cell = floor(p);
	return mix(mix(speck(cell), speck(cell + vec2(1,0)), f.x),
	           mix(speck(cell + vec2(0,1)), speck(cell + vec2(1,1)), f.x), f.y);
}

void fragment() {
	vec3 pigment = COLOR.rgb;
	float detail = 1.0 - smoothstep(12.0, 57.0, length(VERTEX));
	if (detail > 0.0) {
		vec2 p = local.xz + vec2(0.51, -0.87) * local.y;
		if (material_id < 0.12) {
			float mineral = grain(p * 5.7) - 0.5;
			float vein = sin(local.y * 35.0 + local.x * 6.5 + 4.0 * mineral);
			float flecks = grain(p * 86.0) - 0.5;
			pigment *= 1.0 + detail * (0.37 * mineral + 0.103 * vein + 0.21 * flecks);
			pigment = mix(pigment, vec3(0.102, 0.115, 0.049), smoothstep(0.16, 0.43, mineral) * detail);
		} else if (material_id < 0.5) {
			vec2 bark = vec2(atan(local.x, local.z) * 9.0, local.y * 2.5);
			float fissure = grain(bark) + 0.41 * grain(bark * vec2(3.0, 5.0));
			pigment *= 1.0 + detail * (fissure - 0.7);
		} else {
			float needles = grain(vec2(length(local.xz) * 21.0, local.y * 67.0));
			pigment *= 1.0 + detail * (needles - 0.5) * 0.78;
		}
	}
	ALBEDO = pigment;
	ROUGHNESS = 0.91;
	SPECULAR = 0.22;
}
