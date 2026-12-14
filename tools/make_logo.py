#!/usr/bin/env python3
"""Block-built title logo (Loop 4): 5x7 block font, each block filled
with an atlas tile (grass/stone/brick/planks cycle), dark outline +
drop shadow, transparent background. Output Assets/Resources/logo.png.
Regenerate: python3 tools/make_logo.py (after make_atlas.py)"""
from PIL import Image
ATLAS="Assets/Resources/atlas.png"; TILE=32
GLYPHS={
 "G":[".###.","#...#","#....","#.###","#...#","#...#",".###."],
 "O":[".###.","#...#","#...#","#...#","#...#","#...#",".###."],
 "D":["####.","#...#","#...#","#...#","#...#","#...#","####."],
 "E":["#####","#....","#....","####.","#....","#....","#####"],
 "N":["#...#","##..#","#.#.#","#..##","#...#","#...#","#...#"],
 "U":["#...#","#...#","#...#","#...#","#...#","#...#",".###."],
 "H":["#...#","#...#","#...#","#####","#...#","#...#","#...#"],
 "C":[".###.","#...#","#....","#....","#....","#...#",".###."],
 "R":["####.","#...#","#...#","####.","#.#..","#..#.","#...#"],
 "A":[".###.","#...#","#...#","#####","#...#","#...#","#...#"],
 "F":["#####","#....","#....","####.","#....","#....","#...."],
 "T":["#####","..#..","..#..","..#..","..#..","..#..","..#.."],
 " ":["....."]*7,
}
TILES=[(0,0),(3,0),(2,1),(7,0),(1,1),(4,0)]  # grass,stone,brick,planks,sand,cobble
LINES=["GOOD ENOUGH","CRAFT"]
CELL=14; GAP=6; LINE_GAP=18; PAD=16
def line_w(s): return len(s)*(5*CELL+GAP)-GAP
W=max(line_w(l) for l in LINES)+PAD*2
H=len(LINES)*7*CELL+(len(LINES)-1)*LINE_GAP+PAD*2
atlas=Image.open(ATLAS).convert("RGBA")
img=Image.new("RGBA",(W,H),(0,0,0,0))
shadow=Image.new("RGBA",(W,H),(0,0,0,0))
for li,line in enumerate(LINES):
    x0=(W-line_w(line))//2; y0=PAD+li*(7*CELL+LINE_GAP)
    for ci,ch in enumerate(line):
        tx,ty=TILES[(ci+li*3)%len(TILES)]
        tile=atlas.crop((tx*TILE,ty*TILE,tx*TILE+TILE,ty*TILE+TILE)).resize((CELL,CELL),Image.NEAREST)
        for row in range(7):
            for col in range(5):
                if GLYPHS[ch][row][col]=="#":
                    x=x0+ci*(5*CELL+GAP)+col*CELL; y=y0+row*CELL
                    # outline block behind, slightly larger
                    for dx,dy in ((-2,0),(2,0),(0,-2),(0,2)):
                        shadow.paste((18,22,28,255),(x+dx,y+dy,x+dx+CELL,y+dy+CELL))
                    img.paste(tile,(x,y))
out=Image.alpha_composite(shadow,img)
# drop shadow offset
final=Image.new("RGBA",(W+6,H+6),(0,0,0,0))
sil=Image.new("RGBA",out.size,(0,0,0,0))
sil.putalpha(out.split()[3].point(lambda a: 140 if a else 0))
final.alpha_composite(sil,(5,5)); final.alpha_composite(out,(0,0))
final.save("Assets/Resources/logo.png")
print("wrote Assets/Resources/logo.png",final.size)
