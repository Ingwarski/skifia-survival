shader_type spatial;
render_mode cull_disabled, depth_draw_never, specular_schlick_ggx;

uniform float seconds;
uniform vec3 weather_phase;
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
	// Fade slopes before the cubic mesh can no longer resolve a wavelength.
	swell_slope = wave.yz * (1.0 - smoothstep(12.0, 63.0, length(VERTEX.xz)));
	surface = vec3(p.x, VERTEX.y, p.y);
}

vec4 wavelet(vec2 uv) {
	vec4 sample_data = texture(wave_noise, uv);
	return vec4((sample_data.xy - vec2(128.0 / 255.0)) * 0.25, sample_data.zw);
}

float swash(float depth_m, float range_m, float footprint, vec4 wind, vec4 chop, float drift) {
	// A wave front travels landward. Let its broken tail retreat on a slower cycle.
	float beach = depth_m + 0.23 * (wind.z - 0.5) + 0.092 * (chop.z - 0.5);
	float run_up = 0.112 + 0.063 * sin(1.53 * seconds + 4.2 * drift);
	float rim = 1.0 - smoothstep(0.012, 0.067 + footprint, abs(beach - run_up));
	float wash = 1.0 - smoothstep(0.03, 0.29 + run_up, beach);
	float flecks = smoothstep(0.33, 0.71, 0.48 * wind.z + 0.28 * chop.z + 0.24 * chop.w);
	float breaker = sin(14.0 * beach + 2.1 * seconds + 5.4 * drift);
	float crest = smoothstep(0.40, 0.98, breaker) * (1.0 - smoothstep(0.11, 0.77, beach));
	float froth = max(wash * 0.38 + rim * 0.62, crest * (0.28 + drift * 0.53));
	float detail = (1.0 - smoothstep(0.055, 0.22, footprint))
		* (1.0 - smoothstep(18.0, 62.0, range_m));
	return mix(0.16 * (1.0 - smoothstep(0.0, 0.64, depth_m)),
		froth * (0.23 + 0.77 * flecks), detail);
}

vec3 scatter_light(float optical, float drift, float storm) {
	// Warm light drops out first. Use the same slow offshore bands as the surface wind.
	vec3 clear = mix(vec3(0.018, 0.166, 0.163), vec3(0.061, 0.293, 0.245), drift);
	vec3 deep = vec3(0.005, 0.041, 0.081);
	vec3 water = mix(deep, clear, exp(-vec3(0.48, 0.182, 0.145) * optical));
	return mix(water, vec3(0.031, 0.071, 0.089), 0.64 * storm);
}

void fragment() {
	vec2 p = surface.xz;
	float range_m = length(VERTEX);
	float storm = weather_phase.z;
	vec2 drift_uv = vec2(0.018 * p.x - 0.013 * p.y, 0.013 * p.x + 0.018 * p.y);
	vec4 drift = wavelet(drift_uv + seconds * vec2(0.008, -0.013));
	vec4 wind = wavelet(p * vec2(0.089, 0.186) + seconds * vec2(-0.029, 0.063) + drift.xy);
	vec4 chop = wavelet(p.yx * vec2(0.415, 0.282) + seconds * vec2(0.051, -0.081) + wind.yx * 0.43);
	float grain = 1.0 - smoothstep(9.0, 57.0, range_m);
	vec2 ripples = drift.xy * 0.79 + wind.xy * vec2(1.06, 1.71) + chop.yx * (0.71 * grain);
	vec2 slope = swell_slope + ripples * (0.58 + 0.86 * drift.z + 0.56 * storm);
	vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
	NORMAL = mat3(VIEW_MATRIX) * (FRONT_FACING ? n : -n);
	float incidence = clamp(dot(VIEW, NORMAL), 0.0, 1.0);
	float fresnel = pow(1.0 - incidence, 5.0);
	SPECULAR = 0.255;
	ROUGHNESS = mix(0.142, 0.345, smoothstep(14.0, 210.0, range_m)) + 0.082 * storm;
	if (submerged) {
		// Above the critical angle the water reflects almost all of the incident light.
		ALBEDO = mix(vec3(0.009, 0.066, 0.093), vec3(0.031, 0.215, 0.211), drift.z);
		EMISSION = vec3(0.009, 0.046, 0.052) * smoothstep(0.45, 0.71, incidence);
		ALPHA = mix(0.97, 0.28, smoothstep(0.62, 0.72, incidence));
	} else {
		// Forward+ uses reverse-Z in [0,1]. Measure both vertical depth and optical path.
		float z = textureLod(opaque_depth, SCREEN_UV, 0.0).r;
		vec4 hit = INV_PROJECTION_MATRIX * vec4(SCREEN_UV * 2.0 - 1.0, z, 1.0);
		vec3 bottom = hit.xyz / max(hit.w, 0.000001);
		float optical = length(bottom - VERTEX);
		float depth_m = z < 0.000001 ? 100.0 : max(0.0, surface.y - (INV_VIEW_MATRIX * vec4(bottom, 1.0)).y);
		// Soften contact with sand, even at grazing angles where Fresnel approaches one.
		float footprint = min(fwidth(depth_m), 0.32);
		float contact = smoothstep(0.0, 0.035 + 1.35 * footprint, depth_m);
		float foam = swash(depth_m, range_m, footprint, wind, chop, drift.z);
		vec3 water = scatter_light(optical, drift.z, storm);
		ALBEDO = mix(water, vec3(0.70, 0.775, 0.77), foam);
		ROUGHNESS = mix(ROUGHNESS, 0.78, foam);
		float opacity = 1.0 - exp(-0.25 * optical);
		ALPHA = contact * clamp(0.025 + opacity + fresnel * 0.86 + foam, 0.0, 1.0);
	}
}
