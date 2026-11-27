import json
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw

root=Path(__file__).resolve().parents[1]
output=root/'compatibility/auth-browser'
pages=json.loads((root/'compatibility/auth-dependencies.json').read_text())['pages']
results=[]
for width,height in [(1440,1000),(390,844)]:
    thumb_width=360 if width==1440 else 195
    thumb_height=round(height*thumb_width/width)
    sheet=Image.new('RGB',(thumb_width*2,(thumb_height+32)*len(pages)),'white')
    draw=ImageDraw.Draw(sheet)
    for index,route in enumerate(pages):
        key=route.replace('/','-').replace('.','-')+'-'+str(width)
        images=[Image.open(output/(name+'-'+key+'.png')).convert('RGB') for name in ['original','mvc']]
        difference=ImageChops.difference(*images)
        ratio=sum(1 for pixel in difference.get_flattened_data() if max(pixel)>10)/(width*height)
        results.append({'route':route,'width':width,'differentPixelRatio':ratio,
                        'adminStatusHintMasked':route.startswith('admin/')})
        for column,image in enumerate(images):
            y=index*(thumb_height+32)
            draw.text((column*thumb_width+3,y+3),('Original ' if column==0 else 'MVC ')+route,fill='black')
            sheet.paste(image.resize((thumb_width,thumb_height)),(column*thumb_width,y+32))
    sheet.save(output/('contact-sheet-'+str(width)+'.png'))
(output/'pixel-comparison.json').write_text(json.dumps(results,indent=2))
print(json.dumps(results))
