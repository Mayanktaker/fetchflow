// © Mayanktaker Computers & Web Development | https://mayanktaker.com
using System.Buffers;

namespace XDM.Core.Util
{
    // Byte pools for the download engine.
    //
    // ArrayPool<byte>.Shared stops at a 1 MiB bucket, so every ArrayPool.Shared.Rent of
    // a 5 MiB transfer buffer allocated a brand-new array on the large object heap and
    // the matching Return discarded it. These pools keep the transfer-sized buffers and
    // hand them out again instead of churning the LOH.
    public static class BufferPools
    {
        // Covers the 5 MiB transfer buffer; the pool rounds the rent up internally
        public static readonly ArrayPool<byte> Large =
            ArrayPool<byte>.Create(maxArrayLength: 8 * 1024 * 1024, maxArraysPerBucket: 4);
    }
}
