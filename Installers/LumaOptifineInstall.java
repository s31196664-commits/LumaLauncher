import java.io.File;
import java.lang.reflect.Method;
public final class LumaOptifineInstall {
    public static void main(String[] args) throws Exception {
        if (args.length != 1) throw new IllegalArgumentException("Expected Minecraft directory");
        Class<?> installer = Class.forName("optifine.Installer");
        Method install = installer.getDeclaredMethod("doInstall", File.class);
        install.setAccessible(true);
        install.invoke(null, new File(args[0]).getCanonicalFile());
    }
}
