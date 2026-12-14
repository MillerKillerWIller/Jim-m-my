Imports System
Imports System.IO
Imports System.IO.Pipes
Imports System.Runtime.InteropServices

Namespace Jim_m_my.Core

    ''' <summary>
    ''' Minimal client for the native hook DLLs' named pipe (jimmy_upscaling_ipc).
    ''' Binary layout mirrors <c>jimmy::IPCMessage</c> in NativeHooks/include/jimmy_common.h.
    ''' </summary>
    Public NotInheritable Class NativeIpcClient

        Private Const PipeName As String = "jimmy_upscaling_ipc"
        Private Const ConfigUpdate As UInteger = 1
        ' 4 type + 36 UpscaleConfig (added SwapchainFormat + XeSSRequireGameMV) + 4 processId + 60 padding
        Private Const MessageSize As Integer = 104

        Private Sub New()
        End Sub

        ''' <summary>True if a hook DLL is currently listening on the pipe.</summary>
        Public Shared Function IsHookAvailable() As Boolean
            Try
                Using pipe As New NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.None)
                    pipe.Connect(200)
                    Return pipe.IsConnected
                End Using
            Catch
                Return False
            End Try
        End Function

        ''' <summary>
        ''' Pushes the current upscaling configuration to a running hook DLL.
        ''' Returns False silently when no hook is loaded (game not hooked / already exited).
        ''' Updates config.SwapchainFormat from server response if provided.
        ''' </summary>
        Public Shared Function TrySendConfig(config As UpscaleConfig, gameProcessId As Integer) As Boolean
            If config Is Nothing Then Return False
            Try
                Using pipe As New NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.None)
                    pipe.Connect(300)
                    If Not pipe.IsConnected Then Return False

                    Dim buffer(MessageSize - 1) As Byte
                    BitConverter.GetBytes(ConfigUpdate).CopyTo(buffer, 0)
                    BitConverter.GetBytes(CUInt(config.Mode)).CopyTo(buffer, 4)
                    BitConverter.GetBytes(CUInt(config.FrameGen)).CopyTo(buffer, 8)
                    BitConverter.GetBytes(CUInt(config.Quality)).CopyTo(buffer, 12)
                    BitConverter.GetBytes(config.Sharpness).CopyTo(buffer, 16)
                    BitConverter.GetBytes(If(config.EnableHDR, 1UI, 0UI)).CopyTo(buffer, 20)
                    BitConverter.GetBytes(config.CustomResolutionScale).CopyTo(buffer, 24)
                    BitConverter.GetBytes(config.SwapchainFormat).CopyTo(buffer, 28)
                    BitConverter.GetBytes(If(config.XeSSRequireGameMV, 1UI, 0UI)).CopyTo(buffer, 32)
                    BitConverter.GetBytes(CUInt(gameProcessId)).CopyTo(buffer, 36)

                    pipe.Write(buffer, 0, MessageSize)
                    pipe.Flush()

                    ' Read response - server echoes back current global config (may include swapchainFormat)
                    Dim response(MessageSize - 1) As Byte
                    pipe.ReadExactly(response, 0, MessageSize)

                    ' Parse response config (offset 4 = config start in IPCMessage)
                    If response.Length >= 36 Then
                        Dim swapchainFormat = BitConverter.ToUInt32(response, 4 + 24) ' Type(4) + config offset(24) = SwapchainFormat
                        If swapchainFormat <> 0 AndAlso config.SwapchainFormat = 0 Then
                            config.SwapchainFormat = swapchainFormat
                        End If
                    End If
                    Return True
                End Using
            Catch
                Return False
            End Try
        End Function

    End Class

End Namespace
