1. .NET 6
2. vscode 下载 C# dev kit
3. 打开文件夹 dotnet new classlib -n FarmPanorama -f net6.0

3. 抄模板代码 [SMAPI-Templates/src/SMAPIMod at master · Platonymous/SMAPI-Templates](https://github.com/Platonymous/SMAPI-Templates/tree/master/src/SMAPIMod)

4. ```
   <ItemGroup>
     <PackageReference Include="Pathoschild.Stardew.ModBuildConfig" Version="4.*" />
   </ItemGroup>
   ```

 5. dotnet restore 下载

 6. 编码

	7. ```
    dotnet build 
    编译
    ```







git



git init   



新增 .gitignore

git remote add origin git@github.com:Pathstar/Stardew-Valley-Mods.git

git add . 

git branch -M main         

git status      

git commit -m "init"            

git pull origin main

git push -u origin main



如果仓库有操作:

git pull origin main --allow-unrelated-histories
