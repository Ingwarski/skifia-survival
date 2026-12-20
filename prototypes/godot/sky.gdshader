shader_type sky;

uniform vec3 sun_direction;

float lattice(vec2 p) {
	int i = (int(p.x) & 255) + 256 * (int(p.y) & 255);
	int n = (i * 25173 + 1701) & 65535;
	n = ((n ^ (n >> 7)) * 13807 + 12345) & 65535;
	n = ((n ^ (n >> 5)) * 31243) & 65535;
	return float(n) / 65535.0;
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
	// Warm aerosols collect at the horizon. Keep the zenith cool and the halo local.
	vec3 horizon = mix(vec3(0.38, 0.495, 0.616), vec3(0.94, 0.524, 0.282), pow(facing, 4.0));
	vec3 air = mix(vec3(0.03, 0.121, 0.274), horizon, exp(-4.4 * elevation));
	air += vec3(1.0, 0.645, 0.332) * (0.081 * pow(facing, 12.0) + 0.30 * pow(facing, 68.0));
	vec2 p = ray.xz * vec2(1.7, 2.45) / (elevation + 0.075) + vec2(13.0, 31.0);
	// Thin high streaks above a wind-sheared lower deck. Only runs when baking the sky.
	// Curl the upper layer before stretching it, so it does not read as parallel bands.
	vec2 wisps = vec2(0.82 * p.x + 0.27 * p.y, -0.27 * p.x + 0.82 * p.y);
	wisps.y += 0.74 * vapor(p * 0.84) + 0.18 * vapor(p * 2.14);
	float veil = vapor(wisps * vec2(1.38, 2.85)) * 0.7 + vapor(wisps * vec2(3.7, 6.1)) * 0.3;
	float high_cloud = smoothstep(0.46, 0.86, veil) * smoothstep(0.06, 0.44, elevation);
	air = mix(air, vec3(0.67, 0.717, 0.747), high_cloud * 0.18);
	p.x += 0.52 * vapor(p * 0.73);
	float cloud = cloud_field(p);
	float edge = clamp((cloud - cloud_field(p + 0.092 * sun_direction.xz)) * 6.0, 0.0, 1.0);
	float cover = smoothstep(0.49, 0.65, cloud) * smoothstep(0.02, 0.16, elevation);
	cover *= 1.0 - smoothstep(0.979, 0.999, facing);
	vec3 shade = mix(vec3(0.50, 0.529, 0.575), vec3(0.15, 0.185, 0.243),
		smoothstep(0.515, 0.815, cloud));
	vec3 lit = shade + vec3(1.0, 0.653, 0.37) * (0.34 * edge + 0.164 * pow(facing, 8.0));
	air = mix(air, lit, 0.94 * cover);
	return mix(vec3(0.09, 0.105, 0.10), air, smoothstep(-0.20, 0.0, ray.y));
}

void sky() {
	// Shade the clouds once into the reflection sky. Keep the visible disc sharp.
	if (AT_CUBEMAP_PASS) {
		COLOR = dawn(EYEDIR);
	} else {
		float to_sun = length(EYEDIR - sun_direction);
		float disc = 1.0 - smoothstep(0.0041, 0.0058, to_sun);
		float aureole = 0.00055 / (to_sun * to_sun + 0.00078);
		COLOR = texture(RADIANCE, EYEDIR).rgb + vec3(1.0, 0.71, 0.43) * (4.5 * disc + aureole);
	}
}
