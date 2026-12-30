using UnityEngine;

// SANABI Android port - differences between a PC's graphics chip and a phone's. NOT game code.
public static class PortGpu
{
	// Off only while the test app measures what the waiting costs (see GpuParticleEmitter.cs).
	public static bool Allowed = true;

	public static bool NoWaiting => Allowed && SystemInfo.supportsAsyncGPUReadback;

	// A PC hands out cleared graphics memory, a phone hands out whatever was there before. The game counts on cleared memory:
	// unused drops of the rain and the cables got old rubbish as their size = invisible squares over the whole screen, more after each level start.
	public static ComputeBuffer Cleared(ComputeBuffer buffer)
	{
		buffer.SetData(new byte[buffer.count * buffer.stride]);
		return buffer;
	}
}
