using Microsoft.Win32.SafeHandles;
using System;
using System.Runtime.InteropServices;
using System.Text;
using LevelPost;

namespace AssetStudio.FbxInterop
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct Color
    {
        public float R;
        public float G;
        public float B;
        public float A;
    }

    // Generally the technique from Steamworks.NET
    class Utf8StringHandle : SafeHandleZeroOrMinusOneIsInvalid
    {

        static Utf8StringHandle()
        {
            Utf8 = new UTF8Encoding(false);
        }

        public Utf8StringHandle(string str)
            : base(true)
        {
            IntPtr buffer;

            if (str == null)
            {
                buffer = IntPtr.Zero;
            }
            else
            {
                if (str.Length == 0)
                {
                    buffer = Marshal.AllocHGlobal(1);

                    unsafe
                    {
                        *(byte*)buffer = 0;
                    }
                }
                else
                {
                    var strlen = Utf8.GetByteCount(str);
                    var strBuffer = new byte[strlen + 1];

                    Utf8.GetBytes(str, 0, str.Length, strBuffer, 0);

                    buffer = Marshal.AllocHGlobal(strBuffer.Length);

                    Marshal.Copy(strBuffer, 0, buffer, strBuffer.Length);
                }
            }

            SetHandle(buffer);
        }

        public static string ReadUtf8StringFromPointer(IntPtr lpstr)
        {
            if (lpstr == IntPtr.Zero || lpstr == new IntPtr(-1))
            {
                return null;
            }

            var byteCount = 0;

            unsafe
            {
                var p = (byte*)lpstr.ToPointer();

                while (*p != 0)
                {
                    byteCount += 1;
                    p += 1;
                }
            }

            if (byteCount == 0)
            {
                return string.Empty;
            }

            var strBuffer = new byte[byteCount];

            Marshal.Copy(lpstr, strBuffer, 0, byteCount);

            var str = Utf8.GetString(strBuffer);

            return str;
        }

        protected override bool ReleaseHandle()
        {
            if (!IsInvalid)
            {
                Marshal.FreeHGlobal(handle);
            }

            return true;
        }

        private static readonly UTF8Encoding Utf8;

    }

    static class FbxExporterContext
    {
        private const string FbxDllName = "AssetStudioFBXNative";

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxCreateContext();

        public static bool AsFbxInitializeContext(IntPtr context, string fileName, float scaleFactor, int versionIndex, bool isAscii, bool is60Fps, out string errorMessage)
        {
            bool b;
            IntPtr pErrMsg;

            using (var fileNameUtf8 = new Utf8StringHandle(fileName))
            {
                b = AsFbxInitializeContext(context, fileNameUtf8.DangerousGetHandle(), scaleFactor, versionIndex, isAscii, is60Fps, out pErrMsg);
            }

            errorMessage = Utf8StringHandle.ReadUtf8StringFromPointer(pErrMsg);

            return b;
        }

        // Do not free the pointer strErrorMessage
        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool AsFbxInitializeContext(IntPtr context, IntPtr strFileName, float scaleFactor, int versionIndex, [MarshalAs(UnmanagedType.Bool)] bool isAscii, [MarshalAs(UnmanagedType.Bool)] bool is60Fps, out IntPtr strErrorMessage);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxDisposeContext(ref IntPtr ppContext);

        public static void AsFbxSetFramePaths(IntPtr context, string[] framePaths)
        {
            var framePathCount = framePaths.Length;

            if (framePathCount == 0)
            {
                AsFbxSetFramePaths(context, Array.Empty<IntPtr>(), 0);
            }
            else
            {
                var utf8Paths = new Utf8StringHandle[framePathCount];

                try
                {
                    for (var i = 0; i < framePathCount; i += 1)
                    {
                        utf8Paths[i] = new Utf8StringHandle(framePaths[i]);
                    }

                    var pathPointers = new IntPtr[framePathCount];

                    for (var i = 0; i < framePathCount; i += 1)
                    {
                        pathPointers[i] = utf8Paths[i].DangerousGetHandle();
                    }

                    AsFbxSetFramePaths(context, pathPointers, framePathCount);
                }
                finally
                {
                    foreach (var path in utf8Paths)
                    {
                        path?.Dispose();
                    }
                }
            }
        }

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxSetFramePaths(IntPtr context, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] strFramePaths, int count);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxExportScene(IntPtr context);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxGetSceneRootNode(IntPtr context);

        public static IntPtr AsFbxExportSingleFrame(IntPtr context, IntPtr parentNode, string framePath, string frameName, in Vector3 localPosition, in Vector3 localRotation, in Vector3 localScale)
        {
            using (var framePathUtf8 = new Utf8StringHandle(framePath))
            {
                using (var frameNameUtf8 = new Utf8StringHandle(frameName))
                {
                    return AsFbxExportSingleFrame(context, parentNode, framePathUtf8.DangerousGetHandle(), frameNameUtf8.DangerousGetHandle(), localPosition.x, localPosition.y, localPosition.z, localRotation.x, localRotation.y, localRotation.z, localScale.x, localScale.y, localScale.z);
                }
            }
        }

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxExportSingleFrame(IntPtr context, IntPtr parentNode, IntPtr strFramePath, IntPtr strFrameName, float localPositionX, float localPositionY, float localPositionZ, float localRotationX, float localRotationY, float localRotationZ, float localScaleX, float localScaleY, float localScaleZ);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxSetJointsNode_CastToBone(IntPtr context, IntPtr node, float boneSize);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxSetJointsNode_BoneInPath(IntPtr context, IntPtr node, float boneSize);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxSetJointsNode_Generic(IntPtr context, IntPtr node);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxPrepareMaterials(IntPtr context, int materialCount, int textureCount);

        public static IntPtr AsFbxMeshCreateMesh(IntPtr context, IntPtr frameNode, string name)
        {
            using (var nameUtf8 = new Utf8StringHandle(name))
            {
                return AsFbxMeshCreateMesh(context, frameNode, nameUtf8.DangerousGetHandle());
            }
        }

        public static IntPtr AsFbxCreateTexture(IntPtr context, string matTexName, string fileName)
        {
            using (var matTexNameUtf8 = new Utf8StringHandle(matTexName))
            {
                using (var fileNameUtf8 = new Utf8StringHandle(fileName))
                {
                    return AsFbxCreateTexture(context, matTexNameUtf8.DangerousGetHandle(), fileNameUtf8.DangerousGetHandle());
                }
            }
        }

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxCreateTexture(IntPtr context, IntPtr strMatTexName, IntPtr strFileName);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxLinkTexture(int dest, IntPtr texture, IntPtr material, float offsetX, float offsetY, float scaleX, float scaleY);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxMeshCreateClusterArray(int boneCount);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshDisposeClusterArray(ref IntPtr ppArray);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxMeshCreateCluster(IntPtr context, IntPtr boneNode);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshAddCluster(IntPtr array, IntPtr cluster);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxMeshCreateMesh(IntPtr context, IntPtr frameNode, IntPtr strName);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshInitControlPoints(IntPtr mesh, int vertexCount);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshCreateElementNormal(IntPtr mesh);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshCreateDiffuseUV(IntPtr mesh, int uv);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshCreateNormalMapUV(IntPtr mesh, int uv);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshCreateElementTangent(IntPtr mesh);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshCreateElementVertexColor(IntPtr mesh);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshCreateElementMaterial(IntPtr mesh);

        public static IntPtr AsFbxCreateMaterial(IntPtr pContext, string matName, in Color diffuse, in Color ambient, in Color emissive, in Color specular, in Color reflection, float shininess, float transparency)
        {
            using (var matNameUtf8 = new Utf8StringHandle(matName))
            {
                return AsFbxCreateMaterial(pContext, matNameUtf8.DangerousGetHandle(), diffuse.R, diffuse.G, diffuse.B, ambient.R, ambient.G, ambient.B, emissive.R, emissive.G, emissive.B, specular.R, specular.G, specular.B, reflection.R, reflection.G, reflection.B, shininess, transparency);
            }
        }

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxCreateMaterial(IntPtr pContext, IntPtr pMatName,
            float diffuseR, float diffuseG, float diffuseB,
            float ambientR, float ambientG, float ambientB,
            float emissiveR, float emissiveG, float emissiveB,
            float specularR, float specularG, float specularB,
            float reflectR, float reflectG, float reflectB,
            float shininess, float transparency);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern int AsFbxAddMaterialToFrame(IntPtr frameNode, IntPtr material);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxSetFrameShadingModeToTextureShading(IntPtr frameNode);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshSetControlPoint(IntPtr mesh, int index, float x, float y, float z);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshAddPolygon(IntPtr mesh, int materialIndex, int index0, int index1, int index2);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshElementNormalAdd(IntPtr mesh, int elementIndex, float x, float y, float z);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshElementUVAdd(IntPtr mesh, int elementIndex, float u, float v);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshElementTangentAdd(IntPtr mesh, int elementIndex, float x, float y, float z, float w);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshElementVertexColorAdd(IntPtr mesh, int elementIndex, float r, float g, float b, float a);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshSetBoneWeight(IntPtr pClusterArray, int boneIndex, int vertexIndex, float weight);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxMeshCreateSkinContext(IntPtr context, IntPtr frameNode);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshDisposeSkinContext(ref IntPtr ppSkinContext);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool FbxClusterArray_HasItemAt(IntPtr pClusterArray, int index);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        private unsafe static extern void AsFbxMeshSkinAddCluster(IntPtr pSkinContext, IntPtr pClusterArray, int index, float* pBoneMatrix);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMeshAddDeformer(IntPtr pSkinContext, IntPtr pMesh);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxAnimCreateContext([MarshalAs(UnmanagedType.Bool)] bool eulerFilter);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimDisposeContext(ref IntPtr ppAnimContext);

        public static void AsFbxAnimPrepareStackAndLayer(IntPtr pContext, IntPtr pAnimContext, string takeName)
        {
            using (var takeNameUtf8 = new Utf8StringHandle(takeName))
            {
                AsFbxAnimPrepareStackAndLayer(pContext, pAnimContext, takeNameUtf8.DangerousGetHandle());
            }
        }

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimPrepareStackAndLayer(IntPtr pContext, IntPtr pAnimContext, IntPtr strTakeName);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimLoadCurves(IntPtr pNode, IntPtr pAnimContext);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimBeginKeyModify(IntPtr pAnimContext);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimEndKeyModify(IntPtr pAnimContext);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimAddScalingKey(IntPtr pAnimContext, float time, float x, float y, float z);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimAddRotationKey(IntPtr pAnimContext, float time, float x, float y, float z);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimAddTranslationKey(IntPtr pAnimContext, float time, float x, float y, float z);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimApplyEulerFilter(IntPtr pAnimContext, float filterPrecision);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern int AsFbxAnimGetCurrentBlendShapeChannelCount(IntPtr pAnimContext, IntPtr pNode);

        public static bool AsFbxAnimIsBlendShapeChannelMatch(IntPtr pAnimContext, int channelIndex, string channelName)
        {
            using (var channelNameUtf8 = new Utf8StringHandle(channelName))
            {
                return AsFbxAnimIsBlendShapeChannelMatch(pAnimContext, channelIndex, channelNameUtf8.DangerousGetHandle());
            }
        }

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool AsFbxAnimIsBlendShapeChannelMatch(IntPtr pAnimContext, int channelIndex, IntPtr strChannelName);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimBeginBlendShapeAnimCurve(IntPtr pAnimContext, int channelIndex);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimEndBlendShapeAnimCurve(IntPtr pAnimContext);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxAnimAddBlendShapeKeyframe(IntPtr pAnimContext, float time, float value);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern IntPtr AsFbxMorphCreateContext();

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMorphInitializeContext(IntPtr pContext, IntPtr pMorphContext, IntPtr pNode);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMorphDisposeContext(ref IntPtr ppMorphContext);

        public static void AsFbxMorphAddBlendShapeChannel(IntPtr pContext, IntPtr pMorphContext, string channelName)
        {
            using (var channelNameUtf8 = new Utf8StringHandle(channelName))
            {
                AsFbxMorphAddBlendShapeChannel(pContext, pMorphContext, channelNameUtf8.DangerousGetHandle());
            }
        }

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMorphAddBlendShapeChannel(IntPtr pContext, IntPtr pMorphContext, IntPtr strChannelName);

        public static void AsFbxMorphAddBlendShapeChannelShape(IntPtr pContext, IntPtr pMorphContext, float weight, string shapeName)
        {
            using (var shapeNameUtf8 = new Utf8StringHandle(shapeName))
            {
                AsFbxMorphAddBlendShapeChannelShape(pContext, pMorphContext, weight, shapeNameUtf8.DangerousGetHandle());
            }
        }

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMorphAddBlendShapeChannelShape(IntPtr pContext, IntPtr pMorphContext, float weight, IntPtr strShapeName);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMorphCopyBlendShapeControlPoints(IntPtr pMorphContext);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMorphSetBlendShapeVertex(IntPtr pMorphContext, uint index, float x, float y, float z);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMorphCopyBlendShapeControlPointsNormal(IntPtr pMorphContext);

        [DllImport(FbxDllName, CallingConvention = CallingConvention.Winapi)]
        public static extern void AsFbxMorphSetBlendShapeVertexNormal(IntPtr pMorphContext, uint index, float x, float y, float z);

    }
}
