"""崖の岩 p_cliff を、閉じた岩 2 つ（立てた岩と、横たわる岩）を組み合わせて作る。元の素材 rock_face_01 は片側の面しか無く、裏へ回ると消えるため使わない。"""
import sys, pathlib, math; sys.path.insert(0, str(pathlib.Path(__file__).parent))
from common import *
from mathutils import Matrix
def put(q, m):
    A = np.array(m.to_3x3()); p = np.asarray(q['pos'], float); c = (p.max(0) + p.min(0)) / 2; n = np.asarray(q['nrm'], float) @ np.linalg.inv(A); return dict(q, pos=(p - c) @ A.T + np.array(m.translation), nrm=n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9))
r = math.radians
for lod in (0, 1):
    a, b = (read_mesh(OUT / f'Meshes/p_{n}_LOD{lod}.bytes')[0] for n in ('moss1', 'moss2'))
    up = Matrix.Translation((-.55, .25, 1.55)) @ Matrix.Rotation(r(9), 4, 'Y') @ Matrix.Rotation(r(82), 4, 'X') @ Matrix.Diagonal((1.35, 1.12, 1.35, 1)); low = Matrix.Translation((.75, -.35, .72)) @ Matrix.Rotation(r(62), 4, 'Z') @ Matrix.Rotation(r(8), 4, 'X') @ Matrix.Diagonal((1.25, 1.35, 1.75, 1))
    P = [put(a, up), put(b, low)]; k = len(P[0]['pos']); q = {f: np.concatenate([np.asarray(x[f]) for x in P]) for f in ('pos', 'nrm', 'uv', 'uv2', 'col')}; z = q['pos'][:, 2].min(); q['pos'][:, 2] -= z; write_mesh(OUT / f'Meshes/p_cliff_LOD{lod}.bytes', [dict(name='prop', idx=np.concatenate([P[0]['idx'], np.asarray(P[1]['idx']) + k]), **q)]); print('@@ cliff', lod, len(P[0]['idx']) + len(P[1]['idx']), '三角形', np.round(q['pos'].max(0) - q['pos'].min(0), 2))
