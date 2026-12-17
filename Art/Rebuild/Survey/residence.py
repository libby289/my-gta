"""Common metric rules for residence_court(), plan.py and the footprint audit.

References © OpenStreetMap contributors, ODbL 1.0, see research/raw/relations.json.
First twelve relations describe a closed ring. Only 1545613793 opens to the west.
The entrance passage below the east wing and all heights are design assumptions.
"""
from dataclasses import dataclass

OSM_IDS = (4603854, 4603845, 4603856, 4603855, 4603858, 4603857,
           4603860, 4603859, 4603861, 4603851, 4603852, 4603853, 1545613793)


@dataclass(frozen=True)
class Court:
    key: str
    width: float
    depth: float

    @property
    def closed(self):
        return self.key != 'dorm-m'

    @property
    def gap(self):
        return 21.6 if self.closed else 23.0

    @property
    def span(self):
        return self.depth + self.gap

    @property
    def link_width(self):
        return 12.0 if self.key == 'dorm-l' else 9.5 if self.closed else 9.0

    @property
    def link(self):
        return (-1 if self.closed else 1) * (self.width - self.link_width) / 2

    @property
    def outer(self):
        return self.width / 2 - (7.3 if self.key == 'dorm-l' else 5.3)

    @property
    def inner(self):
        return self.outer - 11.1

    @property
    def core(self):
        return self.inner - 6.95

    def plot(self, x, z, *, roof=True):
        """Shapely stays out of Blender. Leave a 6.4 m ground-level cross passage."""
        from shapely import box, union_all
        wing = self.width * .5
        rear, mid = z + self.span, z + self.span * .5
        boxes = [box(x - wing, y - self.depth / 2, x + wing, y + self.depth / 2) for y in (z, rear)]
        boxes.append(box(x + self.link - self.link_width / 2, mid - self.gap / 2,
                         x + self.link + self.link_width / 2, mid + self.gap / 2))
        if self.closed:
            free = 0 if roof else 3.2
            for side in (-1, 1):
                boxes.append(box(x + self.inner, mid + side * free, x + self.outer, mid + side * 10.8))
                boxes.append(box(x + self.core, mid + side * free, x + self.inner, mid + side * 7.6))
        return union_all(boxes, grid_size=.001)
