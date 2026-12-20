# Builds game/builds/video/SkySquad-demo.mp4 from the clips and raw recordings (tools/record-clips.sh) and the
# voice-over takes in voiceovers/ (gitignored). Each voice line gets matching footage cut to its length, the game
# sound ducked under the voice. Run: python3 -I tools/edit-demo.py (needs ffmpeg). The URL card at the end is
# game/builds/video/edit/url.png, rendered by: swift tools/edit-demo-url.swift game/assets/fonts/PixelifySans.ttf <out.png>
import subprocess, os, json
ROOT="/Users/chang/RiderProjects/Sky Squad"
V=f"{ROOT}/game/builds/video"; RAW=f"{V}/raw"; CL=f"{V}/clips"; VO=f"{ROOT}/voiceovers"
OUT=f"{V}/edit"; os.makedirs(OUT, exist_ok=True)
FONT=f"{ROOT}/game/assets/fonts/PixelifySans.ttf"
LEAD, TAIL = 0.15, 0.30

def dur(p): return float(subprocess.check_output(["ffprobe","-v","error","-show_entries","format=duration","-of","csv=p=0",p]).decode())

# (name, voice file, [ (source, start, end) ... ], options)
segs = [
 ("01-intro",     "20261220 173822", [(f"{RAW}/comeback.avi", 0.0, None)], {}),
 ("02-memes",     "20261220 174014", [(f"{RAW}/comeback.avi", "cont", None)], {}),
 ("03-title",     "20261220 174057", [(f"{RAW}/comeback.avi", "cont", None)], {"extra":1.5}),
 ("04-setup",     "20261220 174222", [(f"{RAW}/opening.avi", 0.0, None)], {}),
 ("05-match",     "20261220 174326", [(f"{RAW}/showcase.avi", 62.40, 74.10), (f"{RAW}/showcase.avi", 44.05, 53.50)], {}),
 ("06-victory",   "20261220 174355", [(f"{RAW}/showcase.avi", 53.50, None)], {"extra":1.5}),
 ("07-cards",     "20261220 174445", [(f"{RAW}/showcase.avi", 170.95, 181.75)], {"fit":"hold"}),
 ("08-smite",     "20261220 174541", [(f"{CL}/05-smite.mp4", 0.0, None)], {"fit":"hold"}),
 ("09-outplay",   "20261220 174614", [(f"{CL}/06-outplay.mp4", 0.6, None)], {"fit":"hold"}),
 ("10-skillshot", "20261220 174634", [(f"{CL}/07-skillshot.mp4", 0.0, None)], {"fit":"hold"}),
 ("11-loss",      "20261220 174704", [(f"{CL}/11-loss.mp4", "fromend", None)], {"extra":2.0}),
 ("12-final",     "20261220 174743", [(f"{RAW}/showcase.avi", 222.48, 226.60), (f"{RAW}/showcase.avi", 236.90, None)], {"extra":4.0}),
 ("13-trashtalk", "20261220 174818", [(f"{CL}/13-trashtalk.mp4", 0.0, 5.2), (f"{RAW}/heartbreak.avi", 217.0, None)], {}),
 ("14-champions", "20261220 174839", [(f"{RAW}/showcase.avi", 262.5, None)], {"extra":3.0}),
 ("15-outro",     "20261220 174909", [(f"{CL}/10-attract.mp4", 0.0, None)], {"url":True, "extra":2.0}),
]
VF="scale=1920:1080,fps=60,format=yuv420p"
cursor={}
plan=[]
for name, vo, parts, opt in segs:
    vopath=f"{VO}/{vo}.m4a"; D=round(dur(vopath)+LEAD+TAIL+opt.get("extra",0),3)
    tmp=[]; used=0.0
    for i,(src,s,e) in enumerate(parts):
        if s=="cont": s=cursor[src]
        if s=="fromend": s=max(0.0, dur(src)-D)
        last = i==len(parts)-1
        if last:
            need=D-used
            if opt.get("fit")=="speed": length=e-s
            else:
                avail=(e if e else dur(src))-s
                length=min(need, avail)
        else: length=e-s
        tmp.append((src,s,length)); used+= (length if not (last and opt.get("fit")=="speed") else D-used)
        cursor[src]=s+length
    plan.append((name,vopath,D,tmp,opt))

for name,vopath,D,tmp,opt in plan:
    out=f"{OUT}/{name}.mp4"
    inputs=[]; fc=[]; vlabels=[]; alabels=[]
    before=sum(l for _,_,l in tmp[:-1])
    for i,(src,s,l) in enumerate(tmp):
        inputs+=["-ss",f"{s:.3f}","-t",f"{l:.3f}","-i",src]
        if opt.get("fit")=="speed" and i==len(tmp)-1:
            f=l/(D-before)
            fc.append(f"[{i}:v]{VF},setpts=PTS/{f:.5f}[v{i}]")
            fc.append(f"[{i}:a]aresample=48000,aformat=channel_layouts=stereo,atempo={f:.5f}[a{i}]")
        else:
            fc.append(f"[{i}:v]{VF},setpts=PTS-STARTPTS[v{i}]")
            fc.append(f"[{i}:a]aresample=48000,aformat=channel_layouts=stereo,asetpts=PTS-STARTPTS[a{i}]")
        vlabels.append(f"[v{i}]"); alabels.append(f"[a{i}]")
    n=len(tmp)
    fc.append("".join(v+a for v,a in zip(vlabels,alabels))+f"concat=n={n}:v=1:a=1[vc][ac]")
    # hold the last frame if the footage is shorter than the voice
    vchain=f"[vc]tpad=stop_mode=clone:stop_duration={D}"
    vo_i=n
    inputs+=["-i",vopath]
    if opt.get("url"):
        inputs+=["-loop","1","-i",f"{V}/edit/url.png"]
        fc.append(vchain+f",trim=duration={D}[vt]")
        fc.append(f"[{n+1}:v]format=rgba,fade=t=in:st=0.6:d=0.4:alpha=1[u]")
        fc.append(f"[vt][u]overlay=0:H-190:shortest=1,trim=duration={D}[vout]")
    else:
        fc.append(vchain+f",trim=duration={D}[vout]")
    # Game sound: clearly audible in the gaps (about -15 dB), ducked under the voice by a sidechain compressor.
    fc.append(f"[ac]apad,atrim=duration={D},volume=0.18,afade=t=in:d=0.08,afade=t=out:st={D-0.08}:d=0.08[game]")
    fc.append(f"[{vo_i}:a]aresample=48000,aformat=channel_layouts=stereo,loudnorm=I=-16:TP=-1.5:LRA=11,adelay={int(LEAD*1000)}|{int(LEAD*1000)},apad,atrim=duration={D},asplit=2[voice][key]")
    fc.append("[game][key]sidechaincompress=threshold=0.015:ratio=8:attack=25:release=400:makeup=1[ducked]")
    fc.append("[ducked][voice]amix=inputs=2:duration=first:normalize=0[aout]")
    cmd=["ffmpeg","-v","error","-y",*inputs,"-filter_complex",";".join(fc),"-map","[vout]","-map","[aout]",
         "-c:v","libx264","-preset","medium","-crf","18","-r","60","-c:a","aac","-b:a","192k","-ar","48000","-t",f"{D}",out]
    subprocess.run(cmd,check=True)
    print(f"{name:14s} D={D:6.2f} actual={dur(out):6.2f} parts={[(os.path.basename(s),round(a,2),round(l,2)) for s,a,l in tmp]}")

with open(f"{OUT}/list.txt","w") as f:
    for name,*_ in plan: f.write(f"file '{OUT}/{name}.mp4'\n")
final=f"{V}/SkySquad-demo.mp4"
subprocess.run(["ffmpeg","-v","error","-y","-f","concat","-safe","0","-i",f"{OUT}/list.txt",
  "-vf","fade=t=in:d=0.4","-af","afade=t=in:d=0.3",
  "-c:v","libx264","-preset","medium","-crf","18","-c:a","aac","-b:a","192k",final],check=True)
print("FINAL", final, round(dur(final),2))
