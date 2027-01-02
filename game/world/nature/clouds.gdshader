shader_type canvas_item;
// Shadows of clouds, drawn on whole world pixels with a ragged edge.

global uniform float world_time; // Stands still while the game is paused

varying vec2 world_position;

#include "res://game/world/terrain/noise.gdshaderinc"

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment() {
	vec2 pixel = floor(world_position);
	vec2 place = (pixel - vec2(world_time * 9.0, world_time * 3.0)) / vec2(330.0, 210.0);
	float cloud = 0.62 * smooth_noise(place) + 0.28 * smooth_noise(place * 2.7) + 0.1 * smooth_noise(place * 9.0);
	float shade = cloud > 0.64 ? 0.13 : cloud > 0.61 ? 0.07 : 0.0;
	COLOR = vec4(0.05, 0.08, 0.2, shade);
}
