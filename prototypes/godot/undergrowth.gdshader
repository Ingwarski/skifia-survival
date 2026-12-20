shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_disabled;

uniform float breeze_s;

void vertex() {
	vec3 origin = MODEL_MATRIX[3].xyz;
	float d = distance(CAMERA_POSITION_WORLD.xz, origin.xz);
	if (COLOR.a > 0.25) {
		// Use one stable shape per plant, including petals and stems.
		float spread = fract(dot(origin.xz, vec2(0.317, 0.739)));
		VERTEX.xz *= mix(0.83, 1.22, spread);
		VERTEX.y *= mix(1.12, 0.56, spread);
		float phase = dot(origin.xz, vec2(0.53, 0.32)) + breeze_s * 1.82;
		float gust = sin(phase) * (0.12 + 0.12 * spread);
		vec3 wind = transpose(mat3(MODEL_MATRIX)) * vec3(1.0, 0.0, 0.33);
		VERTEX += wind * gust * max(VERTEX.y, 0.0) / length(MODEL_MATRIX[0].xyz);
	}
	VERTEX *= 1.0 - smoothstep(14.0, 23.0, d);
}

void fragment() {
	// Two-sided ground cover receives sky light from above on both faces.
	NORMAL = normalize(mix(VIEW_MATRIX[1].xyz, FRONT_FACING ? NORMAL : -NORMAL, 0.42));
	// The ridge follows the interpolated blade centre. Retire it before
	// the leaf is too small to resolve, so distant grass doesn't sparkle.
	float ridge = 1.0 - smoothstep(0.008, 0.036, abs(COLOR.a - 0.5));
	float close_leaf = 1.0 - smoothstep(0.04, 0.16, fwidth(COLOR.a));
	vec3 blade = COLOR.rgb * (1.0 + vec3(0.25, 0.13, 0.04) * ridge * close_leaf);
	ALBEDO = COLOR.a > 0.8 ? vec3(0.93, 0.63, 0.11) : blade;
	if (COLOR.a > 0.25) {
		BACKLIGHT = ALBEDO * 0.36;
	}
	ROUGHNESS = 0.96;
}
