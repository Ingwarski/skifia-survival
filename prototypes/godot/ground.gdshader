shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler2D grain_map : repeat_enable, filter_linear_mipmap;
varying vec3 ground_m;
varying float steepness;

void vertex() {
	ground_m = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	steepness = 1.0 - NORMAL.y;
}

// One texel per unit of q. Rotating the sample grids keeps their axes
// independent of the terrain triangles, even on a long, straight shoreline.
float grain(vec2 q) {
	return texture(grain_map, q / 256.0).r - 0.5;
}

float wave(float angle, float depth) {
	// Fade out below a few pixels per period before computing normal gradients.
	return cos(angle) * (1.0 - smoothstep(12.0, 46.0, depth));
}

void fragment() {
	vec2 p = ground_m.xz;
	float h = ground_m.y;
	vec2 q = vec2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
	float region = grain(q * 0.026);
	float mottle = grain(p * 0.17 + 2.5 * region);
	float clump = grain(q * 0.87 + 1.3 * mottle);
	float chips = grain((p + vec2(h, -h * 0.42)) * 4.6);
	float grit = grain(q * 16.0 + chips);
	float flecks = grain(p * 54.0);

	// Break up the painted edges without changing the underlying class IDs.
	float variation = 0.48 * clump + 0.29 * chips + 0.15 * grit;
	vec4 mask = smoothstep(vec4(0.12), vec4(0.88),
		COLOR + COLOR * (1.0 - COLOR) * variation * vec4(3.0, -3.0, 3.0, -3.0));
	float dry = smoothstep(0.15, 0.85, UV.x + UV.x * (1.0 - UV.x) * variation * 3.0);
	float rock = max(mask.b, smoothstep(0.09, 0.31, steepness + variation * 0.09));
	float snow = mask.a * (1.0 - smoothstep(0.13, 0.38, steepness + variation * 0.09));
	float sand = mask.r;
	float wet = sand * (1.0 - smoothstep(-0.2, 0.7, h + 0.18 * clump + 0.06 * chips));

	// Pale grass tips, exposed rusty soil and darker needles under the pines.
	float growth = clamp(0.48 + region + mottle * 0.65 - clump * 0.45, 0.0, 1.0);
	vec3 land = mix(vec3(0.074, 0.128, 0.037), vec3(0.217, 0.210, 0.068), growth);
	land = mix(land, mix(vec3(0.059, 0.086, 0.030), vec3(0.135, 0.089, 0.043), growth), mask.g);
	land = mix(land, mix(vec3(0.193, 0.149, 0.046), vec3(0.397, 0.276, 0.126), growth), dry);
	land *= 1.0 + clump * 0.39 + chips * 0.48 + grit * 0.41;

	// Tilted beds of cool shale and weathered iron oxide. Fine lines fade
	// out as their spacing approaches the pixel footprint.
	float beds = h + dot(p, vec2(0.093, -0.065)) + 1.15 * mottle + 0.11 * clump;
	float ledge = wave(beds * 9.3 + 1.1 * chips, -VERTEX.z);
	float fault = smoothstep(0.56, 0.96, ledge);
	vec3 stone = mix(vec3(0.130, 0.140, 0.153), vec3(0.251, 0.198, 0.151),
		clamp(0.46 - region + mottle + 0.23 * ledge, 0.0, 1.0));
	stone *= 1.0 - 0.26 * fault + 0.41 * chips + 0.30 * grit;
	land = mix(land, stone, rock);
	vec3 frost = vec3(0.775, 0.806, 0.848) * (1.0 + mottle * 0.09 + grit * 0.14);
	land = mix(land, frost, snow);

	float ripple = wave(dot(q, vec2(24.0, 7.0)) + 5.8 * clump + 1.7 * chips, -VERTEX.z * 1.8);
	float shingle = smoothstep(0.16, 0.33, grit - 0.24 * chips);
	vec3 tide = vec3(0.518, 0.398, 0.249) * (1.0 + ripple * 0.056 + chips * 0.18 + grit * 0.17);
	tide = mix(tide, stone, shingle * (0.41 + 0.45 * clump));
	tide = mix(tide, vec3(0.081, 0.106, 0.084), UV.y);
	land = mix(land, tide, sand);
	ALBEDO = min(vec3(1.0), land * (1.0 + region * 0.19 + mottle * 0.22 + flecks * 0.23 - wet * 0.49));
	ROUGHNESS = clamp(0.9 - 0.13 * rock - 0.11 * snow - 0.54 * wet + chips * 0.07, 0.25, 1.0);

	// Height gradients in view space perturb the normal without displacing
	// shared collision vertices or requiring a tangent buffer.
	float relief = mix(0.025 * chips + 0.011 * grit, 0.064 * chips - 0.019 * fault, rock);
	relief = mix(relief, 0.005 * grit + 0.009 * chips, snow);
	relief = mix(relief, 0.004 * ripple + 0.006 * shingle + 0.003 * grit, sand);
	relief += 0.0028 * flecks;
	vec3 dx = dFdx(VERTEX);
	vec3 dy = dFdy(VERTEX);
	vec3 n = normalize(NORMAL);
	vec3 tx = cross(dy, n);
	vec3 ty = cross(n, dx);
	float area = dot(dx, tx);
	vec3 gradient = tx * dFdx(relief) + ty * dFdy(relief);
	NORMAL = normalize(n * max(abs(area), 0.000000001) - gradient * sign(area));
}
