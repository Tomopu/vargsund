"""波形とスペクトログラムの一覧画像。使い方: sheet.py 出力.png ファイル..."""
import sys, pathlib, numpy as np, matplotlib; matplotlib.use("Agg")
import matplotlib.pyplot as plt
from measure import load, SR
out, files = sys.argv[1], sys.argv[2:]
c = 6; r = -(-len(files)//c)
fig, ax = plt.subplots(r*2, c, figsize=(c*3.3, r*2.5), squeeze=False)
for a in ax.flat: a.axis("off")
for i, f in enumerate(files):
    m = load(f).mean(1); y, x = i//c*2, i % c; t = np.arange(len(m))/SR; pk = np.abs(m).max()+1e-9
    ax[y,x].axis("on"); ax[y,x].plot(t, m/pk, lw=.4); ax[y,x].set_xlim(0, t[-1]); ax[y,x].set_yticks([]); ax[y,x].tick_params(labelsize=5)
    ax[y,x].set_title(f"{pathlib.Path(f).stem} pk{20*np.log10(pk):.0f}", fontsize=7, pad=1)
    ax[y+1,x].specgram(m/pk+1e-9, NFFT=1024, Fs=SR, noverlap=768, vmin=-130, vmax=-40, cmap="magma"); ax[y+1,x].set_ylim(0, 12000)
plt.subplots_adjust(0,0,1,.98,.03,.12); plt.savefig(out, dpi=75)
