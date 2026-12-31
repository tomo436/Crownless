shader_type canvas_item;
// Blends two seasons by switching every world pixel at its own moment.
// Neighbouring pixels switch at similar times, so patches, for example of snow, slowly grow together.

uniform sampler2D from_season : filter_nearest;
uniform sampler2D to_season : filter_nearest;
uniform float blend : hint_range(0.0, 1.0) = 1.0;

varying vec2 world_position;

float hash(vec2 p) {
	return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453);
}

float patches(vec2 p) {
	vec2 cell = floor(p);
	vec2 t = smoothstep(0.0, 1.0, fract(p));
	float top = mix(hash(cell), hash(cell + vec2(1.0, 0.0)), t.x);
	float bottom = mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0, 1.0)), t.x);
	return mix(top, bottom, t.y);
}

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec2 pixel = floor(world_position);
	float threshold = 0.55 * patches(pixel / 40.0) + 0.35 * patches(pixel / 9.0) + 0.1 * hash(pixel);
	COLOR = threshold < blend ? texture(to_season, UV) : texture(from_season, UV);
}
