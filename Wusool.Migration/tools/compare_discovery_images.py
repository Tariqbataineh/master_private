import json
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw

root=Path(__file__).resolve().parents[1]
output=root/'compatibility/discovery-browser'
pages=json.loads((root/'compatibility/discovery-dependencies.json').read_text())['pages']
results=[]
for width,height in [(1440,1000),(390,844)]:
    for language in ['ltr','rtl']:
        tw=360 if width==1440 else 195;th=round(height*tw/width)
        sheet=Image.new('RGB',(tw*2,(th+32)*len(pages)),'white');draw=ImageDraw.Draw(sheet)
        for index,route in enumerate(pages):
            key=route.replace('/','-').replace('.','-')+'-'+str(width)+('-rtl' if language=='rtl' else '')
            images=[Image.open(output/(name+'-'+key+'.png')).convert('RGB') for name in ['original','mvc']]
            ratio=sum(1 for p in ImageChops.difference(*images).get_flattened_data() if max(p)>10)/(width*height)
            results.append({'route':route,'width':width,'language':language,'differentPixelRatio':ratio})
            for column,image in enumerate(images):
                y=index*(th+32);draw.text((column*tw+3,y+3),('Original ' if column==0 else 'MVC ')+route,fill='black')
                sheet.paste(image.resize((tw,th)),(column*tw,y+32))
        sheet.save(output/('contact-sheet-'+str(width)+'-'+language+'.png'))
(output/'pixel-comparison.json').write_text(json.dumps(results,indent=2))
print(json.dumps(results))
