[Code]
{ For the installers of all programs, at the end of the script: #include "..\busy-garden\installer\progress.iss" }
{ Tells the window of the garden how much is done, also when Setup is not seen. Without /PROGRESS it does nothing. }
var
  GardenShare: Integer;

<event('CurInstallProgressChanged')>
procedure GardenProgress(CurProgress, MaxProgress: Integer);
var
  Share: Integer;
  Target: String;
begin
  Target := ExpandConstant('{param:PROGRESS|}');
  if (Target = '') or (MaxProgress <= 0) then exit;
  Share := Round(CurProgress * 100.0 / MaxProgress);
  if Share = GardenShare then exit;
  { Somebody is reading it now: the next one comes soon. }
  if SaveStringToFile(Target, IntToStr(Share), False) then GardenShare := Share;
end;
