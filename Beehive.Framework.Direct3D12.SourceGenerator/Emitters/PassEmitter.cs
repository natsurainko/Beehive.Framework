using System.Collections.Generic;
using Beehive.Framework.SourceGenerator.Shared.Models;
using Microsoft.CodeAnalysis.CSharp;

namespace Beehive.Framework.Direct3D12.SourceGenerator.Emitters;

public static class PassEmitter
{
    public static CompilationUnitSyntax Emit(RenderPassModel passModel)
    {
        List<MemberDeclarationSyntax> backendMembers = [];

        if (passModel.Targets.Length > 0)
        {
            backendMembers.Add(FieldPrivateReadonlyArray("_targetHandles", ParseTypeName("CpuDescriptorHandle"), passModel.Targets.Length));
            backendMembers.Add(PrepareTargetsBeforeExecuteMethod(passModel));
        }

        if (passModel.Type == RenderPassType.Graphics)
        {
            backendMembers.InsertRange(0, PipelineStateFields());
            backendMembers.Add(InitializePipelineStateMethod(passModel));
            backendMembers.Add(PreparePipelineStateBeforeExecuteMethod(passModel));
        }
        
        return PartialDeclarationForSymbol(passModel.Class, c => c
            .AddMembers(
                ClassDeclaration("D3D12")
                    .AddModifiers(
                        Token(SyntaxKind.PublicKeyword),
                        Token(SyntaxKind.SealedKeyword)
                    )
                    .WithForwardedBaseConstructor(passModel.Class.InstanceConstructors.Single())
                    .AddMembers([..backendMembers])
            ), c => c
            .AddUsings(
                UsingDirective(ParseName("Beehive.Framework.Content")),
                UsingDirective(ParseName("Beehive.Framework.Direct3D12.Rendering")),
                UsingDirective(ParseName("Beehive.Framework.Direct3D12.Helpers")),
                UsingDirective(ParseName("Silk.NET.Core.Native")),
                UsingDirective(ParseName("Silk.NET.Direct3D12"))
            )
        );
    }

    private static FieldDeclarationSyntax[] PipelineStateFields()
    {
        var initializer = EqualsValueClause(ParseExpression("default"));
        
        return [
            FieldDeclaration(
                    VariableDeclaration(ParseTypeName("ComPtr<ID3D12PipelineState>"))
                        .AddVariables(VariableDeclarator("_pipelineState").WithInitializer(initializer)))
                .AddModifiers(Token(SyntaxKind.PrivateKeyword)),
            FieldDeclaration(
                    VariableDeclaration(ParseTypeName("ComPtr<ID3D12RootSignature>"))
                        .AddVariables(VariableDeclarator("_rootSignature").WithInitializer(initializer)))
                .AddModifiers(Token(SyntaxKind.PrivateKeyword))
        ];
    }
    
    private static MethodDeclarationSyntax PrepareTargetsBeforeExecuteMethod(RenderPassModel passModel)
    {
        // BackBuffer always appears only within Parameters.
        var backBufferTarget = passModel.Targets.FirstOrDefault(target =>
            passModel.Parameters.TryGetValue(target.Resource, out var parameter)
            && parameter.ResourceType == RenderResourceType.BackBuffer);
        var hasDepthStencilTarget = passModel.Targets.Any(target => target is RenderPassModel.DepthStencilTargetModel);
        
        List<StatementSyntax> statements = [];
        List<ParameterSyntax> parameterSyntaxes = [
            Parameter(Identifier("cmd"))
                .WithType(IdentifierName("ID3D12GraphicsCommandList5*")),
            Parameter(Identifier("context"))
                .WithType(IdentifierName("D3D12RenderPassContext"))
        ];
        
        if (backBufferTarget is not null)
        {
            parameterSyntaxes.Add(Parameter(Identifier("backBufferHandle")).WithType(IdentifierName("CpuDescriptorHandle")));
            statements.Add(ParseStatement( $"_targetHandles[Targets.{backBufferTarget.Resource}] = backBufferHandle;"));
        }
        
        statements.Add(ParseStatement("context.SetTargets(_targetHandles);"));
        statements.Add(ParseStatement("fixed (CpuDescriptorHandle* handles = _targetHandles)"));
        statements.Add(Block().AddStatements(hasDepthStencilTarget 
            ? ParseStatement($"cmd->OMSetRenderTargets({passModel.Targets.Length - 1}, handles, false, handles + {passModel.Targets.Length - 1});")
            : ParseStatement($"cmd->OMSetRenderTargets({passModel.Targets.Length}, handles, false, null);")
        ));

        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "PrepareTargetsBeforeExecute")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.UnsafeKeyword)
            )
            .AddParameterListParameters([..parameterSyntaxes])
            .WithBody(Block(statements));
    }

    private static MethodDeclarationSyntax PreparePipelineStateBeforeExecuteMethod(RenderPassModel passModel)
    {
        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "PreparePipelineStateBeforeExecute")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.UnsafeKeyword)
            )
            .AddParameterListParameters(
                Parameter(Identifier("cmd"))
                    .WithType(IdentifierName("ID3D12GraphicsCommandList5*"))
            )
            .WithBody(Block(
                ParseStatement("cmd->SetPipelineState(_pipelineState);"),
                ParseStatement("cmd->SetGraphicsRootSignature(_rootSignature);")
            ));
    }
    
    private static MethodDeclarationSyntax InitializePipelineStateMethod(RenderPassModel passModel)
    {
        List<StatementSyntax> statements = [];

        if (passModel.Shaders.Select(s => s.Bindings.Count).Sum() > 0)
        {
            // TODO: Handle Parameters for Shader Bindings
        }
        else
        {
            // Create an empty Root Signature
            statements.AddRange(
                ((BlockSyntax)ParseStatement( 
                    """
                    {
                        RootSignatureDesc rootSignatureDesc = new();
                        rootSignatureDesc.NumParameters = 0;
                        rootSignatureDesc.PParameters = null;
                        rootSignatureDesc.NumStaticSamplers = 0;
                        rootSignatureDesc.PStaticSamplers = null;
                        rootSignatureDesc.Flags = RootSignatureFlags.None;
                        
                        ComPtr<ID3D10Blob> signature = default;
                        ComPtr<ID3D10Blob> error = default;

                        SilkMarshal.ThrowHResult(api.SerializeRootSignature(ref rootSignatureDesc, D3DRootSignatureVersion.Version1, ref signature, ref error));
                        SilkMarshal.ThrowHResult(device->CreateRootSignature(0, signature.GetBufferPointer(), signature.GetBufferSize(), out _rootSignature));
                    }
                    """)
                ).Statements
            );
        }

        foreach (var shaderModel in passModel.Shaders)
        {
            string shaderResourceName = $"{passModel.Class.ToDisplayString()}.{shaderModel.Type}.dxil";
            string variablePrefix = shaderModel.Type switch
            {
                RenderShaderType.Vertex => "vertex",
                RenderShaderType.Pixel => "pixel",
                RenderShaderType.Compute => "compute",
                _ => throw new ArgumentOutOfRangeException() // Never Reach
            };

            statements.Add(ParseStatement($"byte[] {variablePrefix}ShaderByte = ShaderResources.ReadFromAssembly(GetType().Assembly, \"{shaderResourceName}\");"));
        }
        
        statements.AddRange(
            ((BlockSyntax)ParseStatement( 
                """
                {
                    GraphicsPipelineStateDesc pipelineStateDesc = new();
                    pipelineStateDesc.PRootSignature        = _rootSignature;
                    pipelineStateDesc.RasterizerState       = D3D12RasterizerDesc.Default();
                    pipelineStateDesc.BlendState            = D3D12BlendDesc.Default();
                    pipelineStateDesc.DepthStencilState     = D3D12DepthStencilDesc.Default();
                    pipelineStateDesc.PrimitiveTopologyType = PrimitiveTopologyType.Triangle;
                    pipelineStateDesc.SampleDesc.Count      = 1;
                    pipelineStateDesc.SampleMask            = 0xffffffff;
                }
                """)
            ).Statements
        );

        if (passModel.InputLayoutClass != null)
        {
            // TODO: Handle Input Layout Element
        }
        else
            statements.Add(ParseStatement("pipelineStateDesc.InputLayout = new InputLayoutDesc { NumElements = 0, PInputElementDescs = null };"));

        int rtvIndex = 0;
        bool hasDepthStencilTarget = false;
        foreach (var targetModel in passModel.Targets)
        {
            string fieldName;
            string targetFormat = null;
            
            if (targetModel is RenderPassModel.ColorTargetModel)
                fieldName = $"RTVFormats[{rtvIndex++}]";
            else if (targetModel is RenderPassModel.DepthStencilTargetModel)
            {
                fieldName = "DSVFormat";
                hasDepthStencilTarget = true;
            }
            else
                throw new InvalidOperationException(); // Never Reach
            
            if (passModel.Parameters.TryGetValue(targetModel.Resource, out var parameter))
            {
                if (parameter is RenderPassModel.BackBufferParameterModel)
                    targetFormat = "global::Silk.NET.DXGI.Format.FormatB8G8R8A8Unorm";
                else if (parameter is RenderPassModel.Texture2DParameterModel texture2DParameterModel)
                    ;// targetFormat = texture2DParameterModel.TextureFormat; // TODO:
                else
                    throw new InvalidOperationException(); // TODO: Report
            }
            else if (passModel.Resources.TryGetValue(targetModel.Resource, out var resource))
            {
                if (resource is Texture2DModel texture2DModel)
                    ; // targetFormat = texture2DModel.Format; // TODO:
                else
                    throw new InvalidOperationException(); // TODO: Report
            }
            else
                throw new InvalidOperationException(); // Never Reach
            
            statements.Add(ParseStatement($"pipelineStateDesc.{fieldName} = {targetFormat};"));
        }
        statements.Add(ParseStatement($"pipelineStateDesc.NumRenderTargets = {rtvIndex};"));

        if (!hasDepthStencilTarget)
        {
            statements.Add(ParseStatement($"pipelineStateDesc.DepthStencilState.DepthEnable = false;"));
            statements.Add(ParseStatement($"pipelineStateDesc.DepthStencilState.StencilEnable = false;"));
        }

        List<StatementSyntax> fixedStatements = [];
        List<StatementSyntax> setFieldStatements = [];
        foreach (var shaderModel in passModel.Shaders)
        {
            (string prefix, string variablePrefix) = shaderModel.Type switch
            {
                RenderShaderType.Vertex => ("VS", "vertex"),
                RenderShaderType.Pixel => ("PS", "pixel"),
                RenderShaderType.Compute => ("CS", "compute"),
                _ => throw new ArgumentOutOfRangeException() // Never Reach
            };

            string ptrVariableName = $"{prefix.ToLowerInvariant()}BytePtr";
            string variableName = $"{variablePrefix}ShaderByte";
            
            fixedStatements.Add(ParseStatement($"fixed (byte* {ptrVariableName} = {variableName})"));
            setFieldStatements.Add(ParseStatement($"pipelineStateDesc.{prefix} = new ShaderBytecode {{ PShaderBytecode = {ptrVariableName}, BytecodeLength = (nuint){variableName}.Length }};"));
        }
        
        statements.AddRange(fixedStatements);
        statements.Add(Block()
            .AddStatements([..setFieldStatements])
            .AddStatements(ParseStatement("SilkMarshal.ThrowHResult(device->CreateGraphicsPipelineState(ref pipelineStateDesc, out _pipelineState));"))
        );
        
        return MethodDeclaration(PredefinedType(Token(SyntaxKind.VoidKeyword)), "InitializePipelineState")
            .AddModifiers(
                Token(SyntaxKind.PublicKeyword),
                Token(SyntaxKind.UnsafeKeyword)
            )
            .AddParameterListParameters(
                Parameter(Identifier("device"))
                    .WithType(IdentifierName("ID3D12Device10*")),
                Parameter(Identifier("api"))
                    .WithType(IdentifierName("global::Silk.NET.Direct3D12.D3D12"))
            )
            .WithBody(Block(statements));
    }
}
