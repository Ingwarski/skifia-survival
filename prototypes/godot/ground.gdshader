shader_type spatial;
render_mode diffuse_burley, specular_schlick_ggx;

uniform sampler2D grain_map : repeat_enable, filter_linear_mipmap;
uniform sampler2D slope_map : repeat_disable, filter_linear;
uniform sampler2D meadow_tex : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D stone_tex : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D sand_tex : source_color, repeat_enable, filter_linear_mipmap;
varying vec3 ground_m;

void vertex() {
	ground_m = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

// Ease between texel centres so the bump gradient is continuous across
// the noise lattice. Use the original footprint for stable mip selection.
float grain(vec2 q) {
	vec2 f = fract(q - 0.5);
	vec2 eased = q + f * (1.0 - f) * (2.0 * f - 1.0);
	return textureGrad(grain_map, eased / 256.0, dFdx(q) / 256.0, dFdy(q) / 256.0).r - 0.5;
}

float wave(float angle, float depth) {
	// Fade out below a few pixels per period before computing normal gradients.
	return cos(angle) * (1.0 - smoothstep(12.0, 46.0, depth));
}

// A cubic B-spline evaluated as four hardware-filtered samples. Blend the
// neighbouring slopes independently of which half of the quad is visible.
vec3 hillside(vec2 point) {
	vec2 grid = point * (512.0 / 1500.0);
	vec2 f = fract(grid);
	vec2 g = 1.0 - f;
	vec2 a = g*g*g / 6.0;
	vec2 b = (4.0 - 6.0*f*f + 3.0*f*f*f) / 6.0;
	vec2 d = f*f*f / 6.0;
	vec2 low = a + b;
	vec2 high = 1.0 - low;
	vec2 l = (floor(grid) - 0.5 + b / low) / 513.0;
	vec2 r = (floor(grid) + 1.5 + d / high) / 513.0;
	vec2 north = mix(textureLod(slope_map, l, 0.0).rg, textureLod(slope_map, vec2(r.x, l.y), 0.0).rg, high.x);
	vec2 south = mix(textureLod(slope_map, vec2(l.x, r.y), 0.0).rg, textureLod(slope_map, r, 0.0).rg, high.x);
	vec2 side = 2.0 * mix(north, south, high.y) - 1.0;
	return vec3(side.x, sqrt(max(0.0, 1.0 - dot(side, side))), side.y);
}

void fragment() {
	vec2 p = ground_m.xz;
	float h = ground_m.y;
	vec3 n = normalize(NORMAL);
	if (h > 38.0) {
		n = normalize(mix(n, mat3(VIEW_MATRIX) * hillside(p), smoothstep(38.0, 58.0, h)));
	}
	vec3 world_n = mat3(INV_VIEW_MATRIX) * n;
	float steepness = 1.0 - world_n.y;
	vec2 q = vec2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
	float region = grain(q * 0.026);
	// Warp the meadow at two scales to break up rows in the noise lattice.
	vec2 skew = vec2(0.94 * p.x + 0.34 * p.y, -0.34 * p.x + 0.94 * p.y);
	float mottle = grain(skew * 0.17 + vec2(2.5, -1.7) * region);
	float clump = grain(q * 0.87 + vec2(1.3 * mottle, 2.7 * region - mottle));
	float weathering = grain(vec2(q.x + h * 0.64, q.y - h * 0.48) * 0.42 + vec2(mottle, clump) * 0.55);
	float outcrop = grain(vec2(skew.y + h * 0.7, h - skew.x * 0.82) * 1.07 + 0.84 * weathering);
	// Warp in metres before projecting so adjacent tiles share the same
	// photograph, even at the seam between a cliff and its horizontal cap.
	vec2 warp = vec2(mottle, region) * 1.6 + vec2(region, mottle) * vec2(2.1, -1.4);
	vec3 crag = vec3(p.x + warp.x, -h + region * 2.7 + weathering * 0.42, p.y + warp.y) / 4.2;
	vec3 weights = world_n * world_n;
	weights *= weights;
	weights /= dot(weights, vec3(1.0));
	vec3 cliff = texture(stone_tex, crag.zy).rgb * weights.x
		+ texture(stone_tex, crag.xz).rgb * weights.y
		+ texture(stone_tex, crag.xy).rgb * weights.z;
	vec3 meadow = texture(meadow_tex, (q + warp * 0.68) / 2.0).rgb;
	vec3 beach = texture(sand_tex, (skew + warp) / 7.5).rgb;
	// Normalise by the linear RGB means of the three diffuse maps. This keeps
	// the seasonal colours while retaining the local colour of leaves and grit.
	cliff *= vec3(4.31, 6.87, 11.95);
	meadow *= vec3(3.15, 4.27, 9.51);
	beach *= vec3(4.41, 5.77, 9.12);
	float detail = 1.0 - smoothstep(18.0, 84.0, -VERTEX.z);
	float chips = 0.55 * outcrop + 0.45 * clump;
	float grit = grain(q * 16.0 + warp * 0.85 + vec2(chips, clump) * 0.7);

	// Break up the painted edges without changing the underlying class IDs.
	float variation = 0.42 * mottle + 0.36 * clump + 0.22 * chips;
	vec4 mask = COLOR + COLOR * (1.0 - COLOR) * variation * vec4(1.9, -1.9, 1.9, -1.9);
	float dry = UV.x + UV.x * (1.0 - UV.x) * variation * 1.9;
	float drift = weathering * 0.36 + clump * 0.16 + mottle * 0.39 + outcrop * 0.09;
	float rock = max(mask.b, smoothstep(0.03, 0.38, steepness + variation * 0.19));
	// Gradual drift deposits cover the base of the cliffs. Blending height
	// with the biome keeps the transition off the grid-aligned cell edges.
	float alpine = smoothstep(70.0, 96.0, h + 7.0 * mask.a + 16.0 * drift);
	float snow = alpine * (1.0 - smoothstep(0.025, 0.48, steepness + drift * 0.72));
	float sand = mask.r;
	float wet = sand * (1.0 - smoothstep(-0.2, 0.7, h + 0.18 * clump + 0.06 * chips));

	// Pale grass tips, exposed rusty soil and darker needles under the pines.
	float growth = clamp(0.48 + region + mottle * 0.65 - clump * 0.45, 0.0, 1.0);
	vec3 land = mix(vec3(0.074, 0.128, 0.037), vec3(0.217, 0.210, 0.068), growth);
	land = mix(land, mix(vec3(0.059, 0.086, 0.030), vec3(0.135, 0.089, 0.043), growth), mask.g);
	land = mix(land, mix(vec3(0.193, 0.149, 0.046), vec3(0.397, 0.276, 0.126), growth), dry);
	land *= mix(vec3(1.0), meadow, detail) * (1.0 + clump * 0.26 + grit * 0.17);

	// Broken seams of shale and weathered iron oxide.
	float fault = smoothstep(0.03, 0.44, outcrop - 0.43 * weathering + 0.16 * chips);
	vec3 stone = mix(vec3(0.130, 0.140, 0.153), vec3(0.251, 0.198, 0.151),
		clamp(0.40 - region + 0.65 * mottle + weathering, 0.0, 1.0));
	// Broken fracture lines, without regularly spaced bands around the ridge.
	float seam = weathering + 0.54 * outcrop - 0.27 * mottle + 0.18 * chips;
	float fissure = 1.0 - smoothstep(0.012, 0.078, abs(seam));
	fissure *= smoothstep(0.12, 0.42, steepness) * (1.0 - smoothstep(25.0, 96.0, -VERTEX.z));
	// Keep a faint rock pattern on the distant ridge after the grass fades.
	stone *= mix(vec3(1.0), cliff, 0.22 + 0.78 * detail) * (0.98 - 0.15 * fault + 0.24 * weathering
		+ 0.18 * chips + 0.12 * grit - 0.16 * fissure);
	land = mix(land, stone, rock);
	float wind = smoothstep(-0.21, 0.24, clump - 0.54 * weathering + 0.27 * chips);
	vec3 frost = mix(vec3(0.32, 0.395, 0.49), vec3(0.54, 0.585, 0.62), wind);
	frost *= 1.0 + chips * 0.16 + grit * 0.075;
	land = mix(land, frost, snow);

	float ripple = wave(dot(q, vec2(18.0, 8.0)) + 7.4 * clump + 1.1 * chips, -VERTEX.z * 3.1);
	float shingle = smoothstep(0.15, 0.45, grit - 0.24 * chips);
	vec3 tide = vec3(0.405, 0.316, 0.207) * mix(vec3(1.0), beach, detail);
	tide *= 1.0 + ripple * 0.037 + chips * 0.14 + grit * 0.12;
	tide = mix(tide, stone, shingle * (0.41 + 0.45 * clump));
	tide = mix(tide, vec3(0.081, 0.106, 0.084), UV.y);
	land = mix(land, tide, sand);
	ALBEDO = min(vec3(1.0), land * (1.0 + region * 0.19 + mottle * 0.22 - wet * 0.49));
	// Reflect the sun on exposed wet sand only. Submerged sand is diffuse.
	float exposed = smoothstep(-0.11, 0.12, h);
	SPECULAR = exposed * (0.22 + 0.16 * wet);
	ROUGHNESS = clamp(0.91 - 0.11 * rock - 0.07 * snow - 0.42 * wet * exposed + chips * 0.07, 0.4, 1.0);

	// Height gradients in view space perturb the normal without displacing
	// shared collision vertices or requiring a tangent buffer.
	// Millimetre detail contributes colour only once it is too small to
	// resolve. Differentiating it at that distance creates square highlights.
	float fine = 1.0 - smoothstep(2.0, 9.0, -VERTEX.z);
	float relief = mix(0.018 * chips + fine * 0.005 * grit, 0.021 * chips + 0.036 * weathering - 0.009 * fault, rock);
	relief -= fissure * 0.024;
	relief = mix(relief, 0.029 * wind + 0.006 * chips + fine * 0.0012 * grit, snow);
	relief = mix(relief, 0.0016 * ripple + fine * (0.0012 * shingle + 0.0016 * grit), sand);
	// Restrict the luminance-derived relief to readable close-up detail.
	// The snow layer buries the cracks and litter beneath it.
	vec3 surface_detail = mix(mix(meadow, cliff, rock), beach, sand);
	float micro = clamp(dot(surface_detail, vec3(0.213, 0.715, 0.072)) - 1.0, -0.8, 0.8);
	relief += fine * micro * mix(mix(0.002, 0.008, rock) * (1.0 - snow), 0.004, sand);
	vec3 dx = dFdx(VERTEX);
	vec3 dy = dFdy(VERTEX);
	// Fade subpixel normal detail on grazing views while retaining broad colour.
	float resolved = 1.0 - smoothstep(0.004, 0.09, max(dot(dx, dx), dot(dy, dy)));
	vec3 tx = cross(dy, n);
	vec3 ty = cross(n, dx);
	float area = dot(dx, tx);
	vec3 gradient = tx * dFdx(relief) + ty * dFdy(relief);
	NORMAL = normalize(n * max(abs(area), 0.000000001) - resolved * gradient * sign(area));
}
