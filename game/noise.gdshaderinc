// Noise shared by all shaders of the landscape.

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

float smooth_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 t = smoothstep(0.0, 1.0, fract(p));
	float top = mix(hash(cell), hash(cell + vec2(1.0, 0.0)), t.x);
	float bottom = mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0, 1.0)), t.x);
	return mix(top, bottom, t.y);
}

// When a pixel changes to the next season. Neighbouring pixels switch at similar times,
// so patches, for example of snow, slowly grow together.
float season_threshold(vec2 pixel) {
	return 0.55 * smooth_noise(pixel / 40.0) + 0.35 * smooth_noise(pixel / 9.0) + 0.1 * hash(pixel);
}
