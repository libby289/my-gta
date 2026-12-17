"""Blender geometry shared by the close vegetation and the distant canopy atlas."""
import sys
from math import cos, sin, pi, sqrt
from pathlib import Path
from functools import lru_cache
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
ASSETS = HERE.parents[2] / 'FeicuiCampus/Assets/FeicuiCampus/Resources/Rebuild'
DEST = ASSETS/'JadeLake'
sys.path.insert(0,str(HERE.parent/'Nature'))
from nature_mesh import Sculpture, vec, radial, UP
from vegetation import broadleaf, willow, reed

TREE = [(broadleaf,n) for n in (4210,4129,1532,5383)] + [(willow,3201),(willow,1062)]
SIDE = 1.58


def leaves(name,path):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes,links = mat.node_tree.nodes,mat.node_tree.links
    p = nodes['Principled BSDF']
    p.inputs['Roughness'].default_value = .88
    tex = nodes.new('ShaderNodeTexImage')
    tex.image = bpy.data.images.load(str(path),check_existing=True)
    tex.location=(-560,250)
    links.new(tex.outputs['Color'],p.inputs['Base Color'])
    links.new(tex.outputs['Alpha'],p.inputs['Alpha'])
    return mat


@lru_cache(maxsize=6)
def prototype(i):
    f,seed = TREE[i]
    mesh,_ = f(seed,2)
    top = max(pt[2] for pt in mesh.vertices)
    # Unit height, root at the origin. Fit both foliage LODs inside the reservation.
    limit = .64 if f==willow else .57
    scale = min(1/top, limit / max(sqrt(x*x+y*y) for x,y,z in mesh.vertices))
    mesh.vertices = [(x*scale,y*scale,z/top) for x,y,z in mesh.vertices]
    return mesh


def copy_into(dst,src,x,y,z,h,w,yaw):
    c,s = cos(yaw)*h*w, sin(yaw)*h*w
    n = len(dst.vertices)
    dst.vertices.extend((x+c*u-s*v,y+s*u+c*v,z+h*t) for u,v,t in src.vertices)
    dst.faces.extend(tuple(n+i for i in f) for f in src.faces)
    dst.uvs.extend(src.uvs)
    dst.slots.extend(src.slots)


def bush(mesh,x,y,h,a):
    for j in range(7):
        phi = a+j*2.39996
        at = vec(x,y,h*.38) + radial(phi)*h*.28
        stem = (UP+radial(phi)*(.4+.12*j)).normalized()
        mesh.card(at,radial(phi+pi*.5),stem,h*.94,h*1.15,10+j%3,0,1)


def canopy(mesh,x,y,h,spread,index,yaw):
    def leaf(center,dx,dy,tile):
        n=len(mesh.vertices)
        u,v=tile%4,tile//4
        for a,b in ((-1,-1),(1,-1),(1,1),(-1,1)):
            mesh.vertices.append(tuple(center+a*dx+b*dy))
        mesh.faces.append((n,n+1,n+2,n+3))
        mesh.uvs.append([((u+.5+a*.498)/4,(v+.5+b*.498)/2) for a,b in ((-1,-1),(1,-1),(1,1),(-1,1))])
        mesh.slots.append(0)
    hw = SIDE*h*spread*.5
    # A third, horizontal view keeps the crowns readable from aerial cameras.
    for angle in (yaw,yaw+pi*.5):
        leaf(vec(x,y,h*.5),radial(angle)*hw,UP*(h*SIDE*.5),index)
    leaf(vec(x,y,h*.69),radial(yaw)*hw,radial(yaw+pi*.5)*hw,6+int(index>=4))


def grove(tile,plants,materials,collection):
    fine,far = Sculpture(),Sculpture()
    trees = [prototype(i) for i in range(6)]
    sedge = reed(4173,2)[0]
    for x,y,h,w,idx,yaw in plants['trees']:
        copy_into(fine,trees[idx],x,y,0,h,w,yaw)
        canopy(far,x,y,h,w,idx,yaw)
    for x,y,h,a in plants['bushes']:
        bush(fine,x,y,h,a)
    for x,y,h,a in plants['reeds']:
        copy_into(fine,sedge,x,y,-.71,h,1.,a)
    name = 'Grove%03d'%tile
    pivot = bpy.data.objects.new(name,None)
    collection.objects.link(pivot)
    pivot.empty_display_size = .1
    # Localize the meshes about the tile centre, preserving the global surveyed positions.
    pivot.location = Vector((sum(p[0] for p in plants['trees'])/len(plants['trees']),
                             sum(p[1] for p in plants['trees'])/len(plants['trees']),0))
    for shape,suffix,material in ((fine,'_Near',materials[0]),(far,'_Far',materials[1])):
        obj=shape.object(name+suffix,collection,[material],pivot.location)
        obj.parent=pivot
        obj.location=(0,0,0)
        obj['triangles']=sum(len(f)-2 for f in shape.faces)
        if suffix=='_Far':
            obj.hide_render=True
            obj.hide_set(True)
    return pivot
