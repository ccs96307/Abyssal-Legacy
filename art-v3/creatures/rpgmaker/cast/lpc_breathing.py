"""Build the inhaled pose by translating the already dressed upper body."""
from PIL import Image


def inhale(cel: Image.Image) -> Image.Image:
    # Lift the whole costume above the legs by one complete source pixel.
    # The join sits below the belt and the final rows retain the planted boots.
    width = cel.width
    hip_line = 89
    raised = cel.copy()
    raised.paste(cel.crop((0, 1, width, hip_line + 1)), (0, 0))
    return raised
