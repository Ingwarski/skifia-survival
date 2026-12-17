shader_type sky;

uniform vec3 sun_direction;

float lattice(vec2 p) {
	vec3 q = fract(vec3(p.xyx) * vec3(0.1031, 0.1030, 0.0973));
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float vapor(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(lattice(cell), lattice(cell + vec2(1.0, 0.0)), f.x),
		mix(lattice(cell + vec2(0.0, 1.0)), lattice(cell + vec2(1.0, 1.0)), f.x), f.y);
}

float cloud_field(vec2 p) {
	mat2 curl = mat2(vec2(1.61, 1.23), vec2(-1.23, 1.61));
	float mass = 0.0;
	float weight = 0.51;
	for (int i = 0; i < 5; i++) {
		mass += weight * vapor(p);
		p = curl * p + vec2(12.7, 9.6);
		weight *= 0.50;
	}
	return mass;
}

vec3 dawn(vec3 ray) {
	float elevation = clamp(ray.y, 0.0, 1.0);
	float facing = max(dot(ray, sun_direction), 0.0);
	vec3 horizon = mix(vec3(0.26, 0.363, 0.49), vec3(0.62, 0.315, 0.13), pow(facing, 6.0));
	vec3 zenith = vec3(0.026, 0.105, 0.256);
	vec3 air = mix(horizon, zenith, 1.0 - exp(-6.3 * elevation));
	air += vec3(1.0, 0.54, 0.19) * (0.034 * pow(facing, 14.0) + 0.135 * pow(facing, 72.0));

	// Project a high, uneven cloud deck. The sunward edge catches the morning light.
	vec2 p = ray.xz * vec2(1.7, 2.45) / (elevation + 0.075) + vec2(13.0, 31.0);
	float cloud = cloud_field(p);
	float edge = clamp((cloud - cloud_field(p + 0.092 * sun_direction.xz)) * 6.0, 0.0, 1.0);
	float cover = smoothstep(0.50, 0.65, cloud) * smoothstep(0.02, 0.16, elevation);
	vec3 shade = mix(vec3(0.37, 0.375, 0.387), vec3(0.159, 0.197, 0.247),
		smoothstep(0.52, 0.88, cloud));
	vec3 lit = shade + vec3(1.0, 0.54, 0.22) * (0.24 * edge + 0.105 * pow(facing, 8.0));
	air = mix(air, lit, 0.92 * cover);
	return mix(vec3(0.09, 0.105, 0.10), air, smoothstep(-0.20, 0.0, ray.y));
}

void sky() {
	// Shade the clouds once into the reflection sky. Keep the visible disc sharp.
	if (AT_CUBEMAP_PASS) {
		COLOR = dawn(EYEDIR);
	} else {
		float to_sun = length(EYEDIR - sun_direction);
		float disc = 1.0 - smoothstep(0.0070, 0.0087, to_sun);
		float aureole = 0.00038 / (to_sun * to_sun + 0.00055);
		COLOR = texture(RADIANCE, EYEDIR).rgb + vec3(1.0, 0.59, 0.224) * (3.3 * disc + aureole);
	}
}
