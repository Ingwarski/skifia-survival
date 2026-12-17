shader_type spatial;
render_mode cull_disabled, depth_draw_never, specular_schlick_ggx;

uniform float seconds;
uniform bool submerged;
uniform sampler2D wave_noise : repeat_enable, filter_linear_mipmap;
uniform sampler2D opaque_depth : hint_depth_texture, repeat_disable, filter_nearest;

varying vec3 surface;
varying vec2 swell_slope;

// Height in metres and the two partial derivatives of that height.
vec3 swell(vec2 p, vec2 k, float amplitude, float speed) {
	float phase = dot(p, k) - speed * seconds;
	return amplitude * vec3(sin(phase), k * cos(phase));
}

void vertex() {
	// Cubic spacing preserves detail near the swimmer on a single continuous plane.
	vec2 t = VERTEX.xz / 1800.0;
	VERTEX.xz *= 0.006 + 0.994 * t * t;
	vec2 p = VERTEX.xz + MODEL_MATRIX[3].xz;
	vec3 wave = swell(p, vec2(0.21, -0.39), 0.075, 2.08)
		+ swell(p, vec2(0.94, -0.41), 0.033, 3.17)
		+ swell(p, vec2(-0.58, -1.65), 0.013, 4.14);
	VERTEX.y = wave.x * (1.0 - smoothstep(7.0, 40.0, length(VERTEX.xz)));
	swell_slope = wave.yz;
	surface = vec3(p.x, VERTEX.y, p.y);
}

vec3 wavelet(vec2 uv) {
	vec2 du = vec2(1.0 / 256.0, 0.0);
	float base = texture(wave_noise, uv).r;
	float dx = texture(wave_noise, uv + du.xy).r - base;
	float dz = texture(wave_noise, uv + du.yx).r - base;
	return vec3(dx, dz, base);
}

void fragment() {
	vec2 p = surface.xz;
	vec3 wind = wavelet(p * vec2(0.104, 0.172) + seconds * vec2(-0.034, 0.062));
	vec3 chop = wavelet(p.yx * vec2(0.426, 0.349) + seconds * vec2(0.051, -0.085));
	float range_m = length(VERTEX);
	vec2 slope = swell_slope + wind.xy * 1.45 + chop.yx * 0.77;
	vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
	NORMAL = mat3(VIEW_MATRIX) * (FRONT_FACING ? n : -n);
	float incidence = clamp(dot(VIEW, NORMAL), 0.0, 1.0);
	float fresnel = pow(1.0 - incidence, 5.0);
	SPECULAR = 0.21;
	ROUGHNESS = mix(0.185, 0.35, smoothstep(14.0, 210.0, range_m));
	if (submerged) {
		// Above the critical angle the water reflects almost all of the incident light.
		ALBEDO = vec3(0.025, 0.19, 0.21);
		ALPHA = mix(0.96, 0.32, smoothstep(0.62, 0.72, incidence));
	} else {
		// Forward+ uses reverse-Z in [0,1]. Measure both vertical depth and optical path.
		float z = textureLod(opaque_depth, SCREEN_UV, 0.0).r;
		vec4 hit = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
		vec3 bottom = hit.xyz / max(hit.w, 0.000001);
		float optical = length(bottom - VERTEX);
		float depth_m = max(surface.y - (INV_VIEW_MATRIX * vec4(bottom, 1.0)).y, 0.0);
		// Two moving lines of breakers, with a loose lace of bubbles against the sand.
		float beach = depth_m + 0.16 * (wind.z - 0.5) + 0.045 * (chop.z - 0.5);
		float wash = 0.14 + 0.067 * sin(1.42 * seconds + dot(p, vec2(0.48, 0.19)));
		float band = sin(18.0 * beach + 2.45 * seconds + 1.74 * wind.z);
		float crest = smoothstep(0.33, 0.96, band) * (1.0 - smoothstep(0.23, 0.90, beach));
		float bubbles = smoothstep(0.25, 0.65, wind.z * 0.42 + chop.z * 0.58);
		float foam = clamp((1.0 - smoothstep(0.0, wash, beach)) * 0.85
			+ crest * (0.12 + bubbles * 0.73), 0.0, 1.0);
		vec3 water = mix(vec3(0.026, 0.24, 0.219), vec3(0.004, 0.052, 0.104),
			1.0 - exp(-0.155 * optical));
		ALBEDO = mix(water, vec3(0.63, 0.75, 0.74), foam);
		ROUGHNESS = mix(ROUGHNESS, 0.78, foam);
		float opacity = 1.0 - exp(-0.29 * optical);
		ALPHA = clamp(0.04 + opacity + fresnel * 0.82 + foam, 0.0, 1.0);
	}
}
