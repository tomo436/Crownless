shader_type canvas_item;
// Colours the mountains. Their pictures hold brightness (red), height (green) and the unevenness of the snow line (blue).
// The opacity tells from how many tiles further down a pixel comes, or that there is only a shadow.

uniform float from_snow_line = 58.0; // In pixels above the ground
uniform float to_snow_line = 58.0;
uniform float blend : hint_range(0.0, 1.0) = 1.0;

const vec3 ROCK[7] = {
	vec3(0.20, 0.15, 0.18), vec3(0.28, 0.27, 0.31), vec3(0.36, 0.36, 0.39), vec3(0.46, 0.46, 0.48),
	vec3(0.57, 0.57, 0.57), vec3(0.68, 0.67, 0.64), vec3(0.78, 0.76, 0.71)
};
const vec3 SNOW[7] = {
	vec3(0.20, 0.15, 0.18), vec3(0.50, 0.58, 0.68), vec3(0.58, 0.67, 0.77), vec3(0.69, 0.77, 0.85),
	vec3(0.82, 0.88, 0.93), vec3(0.91, 0.95, 0.98), vec3(0.98, 0.99, 1.0)
};

varying vec2 world_position;
varying flat vec2 mark; // If x is 0, only what comes from y * 16 tiles further down is drawn.

#include "res://game/world/terrain/noise.gdshaderinc"

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
	mark = COLOR.rg;
}

void fragment() {
	vec4 data = texture(TEXTURE, UV);
	float rise = round((1.0 - data.a) * 255.0 / 8.0);
	if (mark.x < 0.5 && (data.a < 0.5 || abs(rise - mark.y * 16.0) > 0.5)) {
		COLOR = vec4(0.0);
	} else if (data.a < 0.5) {
		// A shadow lies on the ground, never on what stands there.
		COLOR = vec4(0.07, 0.07, 0.16, data.a);
	} else {
		int level = int(data.r * 255.0 / 32.0 + 0.5);
		float height = data.g * 255.0;
		float line = season_threshold(floor(world_position)) < blend ? to_snow_line : from_snow_line;
		// Snow slides off dark, steep faces first.
		bool has_snow = height > line + (data.b - 0.5) * 34.0 + (level <= 2 ? 9.0 : 0.0);
		COLOR = vec4(has_snow ? SNOW[level] : ROCK[level], 1.0);
	}
}
