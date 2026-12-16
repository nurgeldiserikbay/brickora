import java.io.InputStream;
import java.nio.file.Path;
import java.security.CodeSigner;
import java.security.MessageDigest;
import java.security.cert.Certificate;
import java.util.Enumeration;
import java.util.Locale;
import java.util.jar.JarEntry;
import java.util.jar.JarFile;

// AAB uses JAR signing. Read every payload entry to trigger the JDK verifier,
// then pin the leaf signer to the operator's independently recorded upload cert.
// Do not require a public CA chain: Android upload certificates are self-signed.
class VerifyUploadSignature {
    static boolean signatureMetadata(String name) {
        String upper = name.toUpperCase(Locale.ROOT);
        if (!upper.startsWith("META-INF/")) return false;
        String leaf = upper.substring(9);
        return !leaf.contains("/") && (leaf.equals("MANIFEST.MF") ||
            leaf.endsWith(".SF") || leaf.endsWith(".RSA") || leaf.endsWith(".DSA") ||
            leaf.endsWith(".EC") || leaf.startsWith("SIG-"));
    }

    public static void main(String[] args) throws Exception {
        if (args.length != 2 || !args[1].matches("[0-9A-F]{64}"))
            throw new IllegalArgumentException("expected artifact and normalized SHA-256 fingerprint");
        int verified = 0;
        byte[] buffer = new byte[65536];
        try (JarFile file = new JarFile(Path.of(args[0]).toFile(), true)) {
            Enumeration<JarEntry> entries = file.entries();
            while (entries.hasMoreElements()) {
                JarEntry entry = entries.nextElement();
                if (entry.isDirectory() || signatureMetadata(entry.getName())) continue;
                try (InputStream stream = file.getInputStream(entry)) {
                    while (stream.read(buffer) != -1) { }
                }
                CodeSigner[] signers = entry.getCodeSigners();
                if (signers == null || signers.length != 1)
                    throw new SecurityException("unsigned or unexpectedly multi-signed payload entry");
                Certificate leaf = signers[0].getSignerCertPath().getCertificates().get(0);
                byte[] digest = MessageDigest.getInstance("SHA-256").digest(leaf.getEncoded());
                StringBuilder hex = new StringBuilder();
                for (byte b : digest) hex.append(String.format(Locale.ROOT, "%02X", b & 255));
                if (!hex.toString().equals(args[1]))
                    throw new SecurityException("payload signer does not match expected upload certificate");
                verified++;
            }
        }
        if (verified == 0) throw new SecurityException("no signed payload entries");
        System.out.println("PASS upload signature: " + verified + " payload entries match pinned certificate");
    }
}
