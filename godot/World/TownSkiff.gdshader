shader_type canvas_item;

void vertex() {
    VERTEX.y += sin(TIME * 1.7) * 1.25;
}
