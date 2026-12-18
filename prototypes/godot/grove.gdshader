shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;

varying vec3 local;
varying float material_id;

uniform float seconds;

void vertex() {
	local = VERTEX;
	material_id = COLOR.a;
	vec2 seed = fract(MODEL_MATRIX[3].xz * vec2(0.1591, 0.4187));
	// Offset the vein field independently on each stone, keeping height
	// local for the soil stain and leaving the collision surface untouched.
	if (material_id < 0.12) {
		local.xz += 6.0 * seed;
	}
	if (material_id > 0.5) {
		// A tree keeps its proportions as its cell switches meshes.
		float crown = fract(dot(MODEL_MATRIX[3].xz, vec2(0.2541, 0.6181)));
		float radius = length(VERTEX.xz);
		VERTEX.xz *= mix(0.81, 1.16, crown);
		// Asymmetric exposure changes the slope of the boughs on each side.
		VERTEX.y += (0.5 - crown) * radius * 0.40 + dot(local.xz, seed - 0.5) * 0.29;
		// A shared air current, with a second travelling ripple on the tips.
		vec3 world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
		float phase = dot(world.xz, vec2(0.34, 0.21)) + seconds * 1.4;
		float gust = sin(phase) + 0.29 * sin(phase * 2.56 + world.y * 1.6);
		float bend = smoothstep(0.14, 2.45, radius) * 0.068;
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
	float footprint = fwidth(UV.x) + 0.23 * fwidth(UV.y);
	if (detail > 0.0) {
		vec2 p = local.xz + vec2(0.51, -0.87) * local.y;
		if (material_id < 0.12) {
			float mineral = grain(p * 3.9) - 0.5;
			float beds = local.y * 8.0 + local.x * 1.75 + 1.9 * mineral;
			float vein = grain(vec2(p.x * 3.7, beds)) - 0.5;
			float flecks = grain(p * 57.0) - 0.5;
			float exposure = smoothstep(-0.1, 0.59, local.y);
			float ridge = abs(vein + 0.62 * mineral);
			float crack = 1.0 - smoothstep(0.006, 0.053, ridge);
			float quartz = smoothstep(0.36, 0.54, ridge + 0.14 * flecks);
			float wear = 0.53 * mineral + 0.28 * vein + 0.30 * flecks - 0.48 * crack;
			pigment *= 1.0 + detail * (wear - 0.42 * (1.0 - exposure));
			pigment += detail * quartz * vec3(0.105, 0.091, 0.069);
			float lichen = smoothstep(0.13, 0.31, mineral + 0.38 * flecks - 0.10 * exposure);
			pigment = mix(pigment, vec3(0.101, 0.115, 0.043), lichen * detail * 0.81);
		} else if (material_id < 0.5) {
			vec2 bark = vec2(atan(local.x, local.z) * 7.0, local.y * 1.82);
			bark.x += 1.65 * grain(bark * 0.34);
			float flakes = grain(bark * vec2(3.4, 5.6)) - 0.5;
			float plates = smoothstep(0.19, 0.65, grain(bark) + 0.34 * flakes);
			pigment *= 1.0 + detail * (0.84 * plates + 0.57 * flakes - 0.55);
		} else {
			// Signed shoulder coordinates keep the cutouts attached to
			// each swaying branch. Retain a continuous woody centre.
			float shoulder = UV.y > 0.0 ? 0.37 : 0.59;
			float envelope = min(UV.x / shoulder, (1.0 - UV.x) / (1.0 - shoulder));
			float edge = abs(UV.y) / max(envelope, 0.001);
			float buds = grain(p * 11.0) - 0.5;
			float stem = UV.x - abs(UV.y) * (0.16 + UV.x * 0.19);
			float clusters = 1.0 - abs(2.0 * fract(stem * 7.3 + shoulder + buds * 0.58) - 1.0);
			float needles = 0.5 - abs(2.0 * fract(stem * 33.0 + buds * 1.28) - 1.0);
			// Fade subpixel cuts before they start to shimmer. Surviving
			// fragments write opaque depth, with no transparent draw pass.
			float fine = 1.0 - smoothstep(0.012, 0.045, footprint);
			float outline = max(0.075, 0.15 + 0.94 * clusters + 0.19 * buds + 0.66 * fine * needles);
			if (edge > mix(1.001, outline, detail)) {
				discard;
			}
			float twig = 1.0 - smoothstep(0.0, 0.085, edge);
			pigment *= 1.0 + detail * (0.56 * fine * needles + 0.76 * buds + 0.26 * edge);
			pigment *= mix(vec3(0.79, 0.83, 0.93), vec3(1.18, 1.12, 0.81), UV.x);
			pigment = mix(pigment, vec3(0.071, 0.048, 0.025), twig * detail * fine);
		}
	}
	ALBEDO = pigment;
	ROUGHNESS = 0.91;
	SPECULAR = 0.22;
}
