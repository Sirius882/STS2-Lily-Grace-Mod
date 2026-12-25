"""Prepare closed enamel plates with stepped, recessed lettering for Blender.
Run in the project's Python environment (fonttools, shapely >= 2.1)."""
from pathlib import Path
import math
import json
import shapely as sh
from shapely.affinity import scale, translate
from fontTools.ttLib import TTFont
from fontTools.pens.basePen import BasePen

ROOT = Path(__file__).resolve().parents[5]
OUT = ROOT / ".cache/lily-portent/facets.json"
FONT = TTFont("C:/Windows/Fonts/cambriab.ttf")
GLYPHS = FONT.getGlyphSet()
CMAP = FONT.getBestCmap()
R = 2/math.sqrt(3)


class Outlines(BasePen):
    def __init__(self):
        super().__init__(GLYPHS)
        self.parts = []

    def _moveTo(self, pt):
        self.pts = [pt]

    def _lineTo(self, pt):
        self.pts.append(pt)

    def _qCurveToOne(self, p1, p2):
        p0 = self.pts[-1]
        for i in range(1, 9):
            t = i/8
            self.pts.append(tuple((1-t)**2*a + 2*t*(1-t)*b + t*t*c for a,b,c in zip(p0,p1,p2)))

    def _closePath(self):
        self.parts.append(sh.Polygon(self.pts).buffer(0))


def glyph(d):
    pen = Outlines()
    GLYPHS[CMAP[ord(d)]].draw(pen)
    return sh.symmetric_difference_all(pen.parts)


def inscription(number):
    figures = []
    x = 0
    for c in str(number):
        g = glyph(c)
        l,b,r,t = g.bounds
        h = .77 if number < 10 else .662
        g = scale(translate(g, -l, -(b+t)/2), h/(t-b), h/(t-b), origin=(0,0))
        figures.append(translate(g, x, 0))
        x += g.bounds[2]+.113
    g = sh.union_all(figures)
    w = g.bounds[2]
    g = translate(g, -w/2, -.055 if number < 10 else -.074)
    g = scale(g, min(.98, .82/w), 1, origin=(0,0))
    if number in (6,9):
        g = g.union(sh.Point(g.bounds[2]+.105, -.39).buffer(.043))
    return g.simplify(.00053)


def plate(number):
    # Distinct cross sections give the rim a polished edge and a shadow on the inlay.
    text = inscription(number)
    base = sh.Polygon([(0,R),(-1,-R/2),(1,-R/2)])
    top = base.buffer(-.052, join_style="mitre").buffer(.021, quad_segs=6)
    back = top.buffer(.009, quad_segs=4)
    lip, mouth, floor = (text.buffer(a,quad_segs=4) for a in (.033,.023,.002))
    assert top.contains(lip), number
    verts, ids, triangles = [], {}, []
    def vertex(xy,z):
        coord = tuple(round(v,8) for v in (*xy,z))
        if coord not in ids:
            ids[coord] = len(verts)
            verts.append(coord)
        return ids[coord]
    def fill(p, mat, z, inner=None, depth=None, flip=False):
        for tri in sh.constrained_delaunay_triangles(p).geoms:
            tri = sh.orient_polygons(tri, exterior_cw=flip)
            f = [vertex(pt,depth if inner is not None and inner.distance(sh.Point(pt))<1e-7 else z)
                 for pt in list(tri.exterior.coords)[:3]]
            if len(set(f))==3:
                triangles.append((mat,*f))
    fill(top-lip, 0, 0)
    fill(lip-mouth, 1, 0, mouth.boundary, -.004)
    fill(mouth-floor, 2, -.004, floor.boundary, -.041)
    fill(floor, 3, -.041)
    fill(back-top, 4, -.019, top.boundary, 0)
    ring = list(sh.orient_polygons(back).exterior.coords)
    for a,b in zip(ring,ring[1:]):
        i,j,k,l = vertex(a,-.019),vertex(a,-.068),vertex(b,-.068),vertex(b,-.019)
        triangles.extend([(4,i,j,k),(4,k,l,i)])
    fill(back,4,-.068,flip=True)
    # Each boundary must be shared exactly once and in opposite winding.
    from collections import Counter
    edges = Counter((a,b) for _,i,j,k in triangles for a,b in ((i,j),(j,k),(k,i)))
    assert all(n==1 and edges[b,a]==1 for (a,b),n in edges.items()), number
    return [verts,triangles]


if __name__ == "__main__":
    OUT.parent.mkdir(exist_ok=True,parents=True)
    plates = [plate(n) for n in range(1,21)]
    OUT.write_text(json.dumps(plates,separators=(',',':')))
    print("20 watertight plates",sum(len(p[1]) for p in plates),"triangles",OUT)
