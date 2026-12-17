(function(folder,stage,contrast,brightness,regions){
var units=app.preferences.rulerUnits;var old=app.displayDialogs, docs=[],prior=app.documents.length?app.activeDocument:null;
function file(n){return new File(folder+"/"+n);}
function openNew(n){var d=app.open(file(n));docs.push(d);return d;}
function png(d,n){var opt=new PNGSaveOptions();d.saveAs(file(n),opt,true,Extension.LOWERCASE);}
try{
 app.displayDialogs=DialogModes.NO;app.preferences.rulerUnits=Units.PIXELS;
 if(stage=="verify"){
 var check=openNew("Master.psd");
 if(check.layers.length<6||check.bitsPerChannel!=BitsPerChannelType.SIXTEEN)throw Error("PSD check failed");
 }else if(stage=="cut"){
 var d=openNew("source.png");
 if(d.mode!=DocumentMode.RGB)d.changeMode(ChangeMode.RGB);
 d.bitsPerChannel=BitsPerChannelType.SIXTEEN;var l=d.activeLayer;
 if(l.isBackgroundLayer)l.isBackgroundLayer=false;
 if(!file("alpha.flag").exists){
 var desc=new ActionDescriptor();desc.putBoolean(stringIDToTypeID("sampleAllLayers"),false);
 executeAction(stringIDToTypeID("autoCutout"),desc,DialogModes.NO);
 var bounds=d.selection.bounds;
 var mk=new ActionDescriptor(), ref=new ActionReference();
 mk.putClass(charIDToTypeID("Nw  "),charIDToTypeID("Chnl"));
 ref.putEnumerated(charIDToTypeID("Chnl"),charIDToTypeID("Chnl"),charIDToTypeID("Msk "));
 mk.putReference(charIDToTypeID("At  "),ref);
 mk.putEnumerated(charIDToTypeID("Usng"),charIDToTypeID("UsrM"),charIDToTypeID("RvlS"));
 executeAction(charIDToTypeID("Mk  "),mk,DialogModes.NO);}
 l.name="Subject | original mask";
 d.saveAs(file("Portrait.psd"),new PhotoshopSaveOptions(),true,Extension.LOWERCASE);
 png(d,"subject.png");
 }else{
 var bg=openNew("plate.png");bg.activeLayer.name="Blender | environment";
 var cut=openNew("Portrait.psd");
 var subject=cut.activeLayer.duplicate(bg,ElementPlacement.PLACEATBEGINNING);
 app.activeDocument=bg;
 bg.activeLayer=bg.layers[0];var front=bg.activeLayer;
 var tone=front.duplicate();tone.name="Light match";tone.grouped=true;
 tone.adjustBrightnessContrast(brightness,contrast);tone.opacity=65;
 var W=bg.width.as("px"),H=bg.height.as("px");
 for(var i=0;i<regions.length;i++){
  var r=regions[i],q=r.box,x=q[0]*W,y=q[1]*H,u=q[2]*W,v=q[3]*H;
  bg.activeLayer=tone;
  var patch=tone.duplicate();patch.name="Retouch "+(i+1)+" | detail + light";bg.activeLayer=patch;
  patch.grouped=true;patch.opacity=100;
  bg.selection.select([[x,y],[u,y],[u,v],[x,v]],SelectionType.REPLACE,Math.min(72,(u-x)*.12,(v-y)*.12),true);
  if(r.detail>0)patch.applyUnSharpMask(r.detail,Math.max(.5,Math.min(2,W/2200)),3);
  if(r.light!=0)patch.adjustBrightnessContrast(r.light,0);
  bg.selection.invert();bg.selection.clear();bg.selection.deselect();
 }
 if(file("foreground.png").exists){
  var fg=openNew("foreground.png");fg.activeLayer.name="Blender | foreground";
  fg.activeLayer.duplicate(bg,ElementPlacement.PLACEATBEGINNING);app.activeDocument=bg;
 }
 var psd=new PhotoshopSaveOptions();psd.layers=true;
 bg.saveAs(file(stage+".psd"),psd,true,Extension.LOWERCASE);
 png(bg,stage+".png");
 var k=Math.min(1,1280/Math.max(bg.width.as("px"),bg.height.as("px")));
 if(k<1)bg.resizeImage(UnitValue(Math.round(bg.width.as("px")*k),"px"),null,null,ResampleMethod.BICUBIC);
 bg.flatten();bg.bitsPerChannel=BitsPerChannelType.EIGHT;var jpg=new JPEGSaveOptions();jpg.quality=9;bg.saveAs(file(stage+".jpg"),jpg,true,Extension.LOWERCASE);
 }
 return "OK";
}finally{app.preferences.rulerUnits=units;for(var i=docs.length-1;i>=0;i--)docs[i].close(SaveOptions.DONOTSAVECHANGES);app.displayDialogs=old;if(prior)app.activeDocument=prior;}
})