using AssetStudio.FbxInterop;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using static AssetStudio.FbxInterop.FbxExporterContext;

namespace LevelPost
{
    interface IMeshWriter : IDisposable
    {
        void PrepareMaterials(IReadOnlyCollection<string> mats);
        void WriteMesh(string matName, object[] mesh);
        void SetObj(string name);
        void SetParent(string name);
    }
    class ObjMeshWriter : IMeshWriter
    {
        int VertOfs = 1;
        StreamWriter File;
        string Filename;
        HashSet<string> UsedMatNames = new HashSet<string>();

        public ObjMeshWriter(string filename)
        {
            Filename = filename;
            File = new StreamWriter(filename);
        }

        public void PrepareMaterials(IReadOnlyCollection<string> mats)
        {
        }

        public void SetObj(string name)
        {
        }

        public void SetParent(string name)
        {
        }

        public void WriteMesh(string matName, object[] mesh)
        {
            string name = (string)mesh[1];
            object[] verts = (object[])mesh[2], uvs = (object[])mesh[3];
            object[] norms = (object[])mesh[6], tris = (object[])mesh[12];

            File.WriteLine("usemtl " + matName);
            UsedMatNames.Add(matName);

            File.WriteLine("o " + name);
            for (int n = verts.Length, i = 1; i < n; i++)
            {
                Vector3 vert = (Vector3)verts[i];
                File.WriteLine("v " + -vert.x + " " + vert.y + " " + vert.z);
            }
            for (int n = norms.Length, i = 1; i < n; i++)
            {
                Vector3 vert = (Vector3)norms[i];
                File.WriteLine("vn " + -vert.x + " " + vert.y + " " + vert.z);
            }
            for (int n = uvs.Length, i = 1; i < n; i++)
            {
                object[] vert = (object[])uvs[i];
                File.WriteLine("vt " + (float)vert[1] + " " + -(float)vert[2]);
            }

            for (int subn = tris.Length, subi = 1; subi < subn; subi++)
            {
                object[] sub = (object[])tris[subi];
                for (int fn = sub.Length, fi = 1; fi < fn; fi += 3)
                {
                    var line = new StringBuilder("f");
                    for (int vn = 3, vi = vn - 1; vi >= 0; vi--)
                    {
                        int v = (int)sub[fi + vi];
                        line.Append(' ');
                        line.Append(VertOfs + v); // vert
                        line.Append('/');
                        line.Append(VertOfs + v); // tex
                        line.Append('/');
                        line.Append(VertOfs + v); // norm
                    }
                    File.WriteLine(line);
                }
            }
            VertOfs += verts.Length - 1;
        }

        public void Dispose()
        {
            File.Dispose();
            using (var fmtl = new StreamWriter(Path.ChangeExtension(Filename, "mtl")))
                foreach (var matName in UsedMatNames)
                {
                    fmtl.WriteLine("newmtl " + matName);
                    fmtl.WriteLine("illum 2");
                    fmtl.WriteLine("Kd 1.00 1.00 1.00");
                    fmtl.WriteLine("Ka 0.00 0.00 0.00");
                    fmtl.WriteLine("Ks 0.00 0.00 0.00");
                    fmtl.WriteLine("d 1.0");
                    fmtl.WriteLine("map_Kd " + matName + ".png");
                }
        }
    }

    class FbxMeshWriter : IMeshWriter
    {
        IntPtr Context;
        IntPtr RootNode;
        IntPtr ParentNode;
        string LastObjName;
        Dictionary<string, IntPtr> CreatedMaterials = new Dictionary<string, IntPtr>();
        Dictionary<string, IntPtr> CreatedTextures = new Dictionary<string, IntPtr>();

        public FbxMeshWriter(string filename)
        {
            Context = AsFbxCreateContext();
            var scaleFactor = 1.0f;
            int versionIndex = 3;
            bool isAscii = false;
            bool is60Fps = true;
            if (!AsFbxInitializeContext(Context, filename, scaleFactor, versionIndex, isAscii, is60Fps, out var errorMessage))
                throw new Exception("AsFbxInitializeContext " + filename + ": " + errorMessage);
            RootNode = AsFbxGetSceneRootNode(Context);
            ParentNode = RootNode;
        }

        ~FbxMeshWriter()
        {
            Dispose();
        }

        public void PrepareMaterials(IReadOnlyCollection<string> mats)
        {
            AsFbxPrepareMaterials(Context, mats.Count, mats.Count);
        }

        public void SetObj(string name)
        {
            LastObjName = name;
            //ParentNode = AsFbxExportSingleFrame(Context, RootNode, name, name,
            //    new Vector3(), new Vector3(), new Vector3() { x = 1, y = 1, z = 1 });
        }

        public void SetParent(string name)
        {
            ParentNode = AsFbxExportSingleFrame(Context, RootNode, name, name,
                new Vector3(), new Vector3(), new Vector3() { x = 1, y = 1, z = 1 });
        }

        public void WriteMesh(string matName, object[] mesh)
        {
            string name = (string)mesh[1];
            object[] verts = (object[])mesh[2], uvs = (object[])mesh[3];
            object[] norms = (object[])mesh[6], tangs = (object[])mesh[7];
            var tris = (object[])mesh[12];
            bool hasNorms = norms.Length != 0;
            bool hasUVs = uvs.Length != 0;
            bool hasTangs = tangs.Length != 0;
            int fbxMatIdx;
            string objName = string.IsNullOrEmpty(LastObjName) ? name : LastObjName;

            var frame = AsFbxExportSingleFrame(Context, ParentNode, objName, objName,
                new Vector3(), new Vector3(), new Vector3() { x = 1, y = 1, z = 1 });
                //frame.LocalPosition, frame.LocalRotation, frame.LocalScale);

            var fbxMesh = AsFbxMeshCreateMesh(Context, frame, name);
            AsFbxMeshInitControlPoints(fbxMesh, verts.Length - 1);
            if (hasNorms)
                AsFbxMeshCreateElementNormal(fbxMesh);
            if (hasUVs)
                AsFbxMeshCreateDiffuseUV(fbxMesh, 0);
            if (hasTangs)
                AsFbxMeshCreateElementTangent(fbxMesh);

            AsFbxMeshCreateElementMaterial(fbxMesh);

            if (!CreatedMaterials.TryGetValue(matName, out var fbxMat))
            {
                var white = new Color { R = 1, G = 1, B = 1, A = 1 };
                var black = new Color { R = 0, G = 0, B = 0, A = 0 };
                Color diffuse = white, ambient = black, emissive = black;
                Color specular = black, reflection = black;
                float shininess = 0;
                float transparency = 0;
                fbxMat = AsFbxCreateMaterial(Context, matName, in diffuse, in ambient, in emissive, in specular, in reflection, shininess, transparency);
                CreatedMaterials.Add(matName, fbxMat);
            }
            fbxMatIdx = AsFbxAddMaterialToFrame(frame, fbxMat);

            if (!CreatedTextures.TryGetValue(matName, out var fbxTex))
            {
                fbxTex = AsFbxCreateTexture(Context, matName, matName + ".png");
                CreatedTextures.Add(matName, fbxTex);
            }
            AsFbxLinkTexture(0, fbxTex, fbxMat, 0, 0, 1, 1);

            AsFbxSetFrameShadingModeToTextureShading(frame);

            for (int subn = tris.Length, subi = 1; subi < subn; subi++)
            {
                object[] sub = (object[])tris[subi];
                for (int fn = sub.Length, fi = 1; fi < fn; fi += 3)
                    AsFbxMeshAddPolygon(fbxMesh, fbxMatIdx, (int)sub[fi], (int)sub[fi + 1], (int)sub[fi + 2]);
            }


            for (int n = verts.Length, i = 1; i < n; i++)
            {
                Vector3 vert = (Vector3)verts[i];
                AsFbxMeshSetControlPoint(fbxMesh, i - 1, vert.x, vert.y, vert.z);
                if (hasNorms)
                {
                    Vector3 norm = (Vector3)norms[i];
                    AsFbxMeshElementNormalAdd(fbxMesh, 0, norm.x, norm.y, norm.z);
                }
                if (hasUVs)
                {
                    object[] uv = (object[])uvs[i];
                    AsFbxMeshElementUVAdd(fbxMesh, 0, (float)uv[1], (float)uv[2]);
                }
                if (hasTangs)
                {
                    Vector4 tang = (Vector4)tangs[i];
                    AsFbxMeshElementTangentAdd(fbxMesh, 0, tang.x, tang.y, tang.z, tang.w);
                }
            }
        }
        public void Dispose()
        {
            if (Context.Equals(IntPtr.Zero))
                return;
            AsFbxExportScene(Context);
            AsFbxDisposeContext(ref Context);
            Context = IntPtr.Zero;
        }
    }

    internal class LevelSaveObj
    {
        Action<string> Log;


        internal static void SaveObj(string filename, string outFilename, Action<string> log)
        {
            new LevelSaveObj() { Log = log }.Run(filename, outFilename);
        }

        private void Run(string filename, string outFilename)
        {
            var matNames = new Dictionary<Guid, string>();
            var objNames = new Dictionary<Guid, string>();
            var objMats = new Dictionary<Guid, string>();
            var meshMats = new Dictionary<Guid, string>();
            var compObj = new Dictionary<Guid, Guid>();
            var compType = new Dictionary<Guid, string>();
            var meshObjs = new Dictionary<Guid, Guid>();
            var transObjs = new Dictionary<Guid, Guid>();
            var objParents = new Dictionary<Guid, Guid>();

            using (var w = new FbxMeshWriter(outFilename))
            {
                var cmds = LevelFile.ReadLevel(filename).cmds;
                foreach (var cmd in cmds)
                {
                    if ((VT)cmd[0] == VT.CmdAssetRegisterMaterial)
                        matNames.Add((Guid)cmd[1], (string)cmd[3]);
                    if ((VT)cmd[0] == VT.CmdLoadAssetFromAssetBundle)
                    {
                        string name = (string)cmd[1];
                        if (name.EndsWith(".mat"))
                            name = name.Substring(0, name.Length - 4);
                        matNames.Add((Guid)cmd[3], name);
                    }
                    if ((VT)cmd[0] == VT.CmdGameObjectSetComponentProperty && (string)cmd[2] == "sharedMaterial")
                        objMats.Add(compObj[(Guid)cmd[1]], matNames[(Guid)cmd[5]]);
                    if ((VT)cmd[0] == VT.CmdGameObjectAddComponent)
                    {
                        compObj[(Guid)cmd[2]] = (Guid)cmd[1];
                        compType[(Guid)cmd[2]] = (string)cmd[3];
                    }
                    if ((VT)cmd[0] == VT.CmdGameObjectSetName)
                        objNames.Add((Guid)cmd[1], (string)cmd[2]);
                    if ((VT)cmd[0] == VT.CmdCreateGameObject)
                        transObjs.Add((Guid)cmd[2], (Guid)cmd[1]);
                    if ((VT)cmd[0] == VT.CmdTransformSetParent && transObjs.ContainsKey((Guid)cmd[1]))
                        objParents.Add(transObjs[(Guid)cmd[1]], transObjs[(Guid)cmd[2]]);
                }
                Guid lastObj = new Guid();
                Guid lastParent = new Guid();
                w.PrepareMaterials(matNames.Values);
                foreach (var cmd in cmds)
                {
                    if ((VT)cmd[0] == VT.CmdSaveAsset && (VT)((object[])cmd[2])[0] == VT.Mesh &&
                        meshMats.TryGetValue((Guid)cmd[1], out var matName))
                    {
                        object[] mesh = (object[])cmd[2];
                        Guid obj = meshObjs[(Guid)cmd[1]];
                        if (obj != lastObj)
                        {
                            Guid parent = objParents[obj];
                            if (parent != lastParent)
                            {
                                w.SetParent(objNames[parent]);
                                lastParent = parent;
                            }
                            w.SetObj(objNames[obj]);
                            lastObj = obj;
                        }
                        w.WriteMesh(matName, mesh);
                    }
                    if ((VT)cmd[0] == VT.CmdGameObjectSetComponentProperty && (string)cmd[2] == "sharedMesh" &&
                        compType[(Guid)cmd[1]] == "MeshFilter")
                    {
                        meshMats.Add((Guid)cmd[5], objMats[compObj[(Guid)cmd[1]]]);
                        meshObjs.Add((Guid)cmd[5], compObj[(Guid)cmd[1]]);
                    }
                }
            }
        }
    }
}