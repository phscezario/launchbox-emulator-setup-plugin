@echo off 

ping -n 2 -w 1000 0.0.0.1 > nul

start "" "%1\Apps\x360ce\x360ce.exe" /WindowState=Minimized

ping -n 5 -w 2000 0.0.0.1 > nul

start /d "%1\Apps\XPADDER\" Xpadder.exe "%1\Apps\XPADDER\Profiles\arcade2.xpadderprofile" "%1\Apps\XPADDER\Profiles\arcade1.xpadderprofile" /m

ping -n 5 -w 1000 0.0.0.1 > nul

start /d "%1\LaunchBox\" BigBox.exe