package de.keckskruemmel.keckslicht.test;

import java.net.DatagramPacket;
import java.net.DatagramSocket;
import java.net.InetAddress;
import java.nio.charset.StandardCharsets;
import net.fabricmc.fabric.api.client.gametest.v1.FabricClientGameTest;
import net.fabricmc.fabric.api.client.gametest.v1.context.ClientGameTestContext;

public class LichtTest implements FabricClientGameTest {
	private volatile String last = "";

	@Override
	public void runTest(ClientGameTestContext context) {
		try (DatagramSocket socket = new DatagramSocket(12772, InetAddress.getLoopbackAddress())) {
			Thread ears = new Thread(() -> {
				byte[] buffer = new byte[1024];
				try {
					while (true) {
						DatagramPacket p = new DatagramPacket(buffer, buffer.length);
						socket.receive(p);
						last = new String(p.getData(), 0, p.getLength(), StandardCharsets.UTF_8);
					}
				} catch (java.io.IOException ignored) {
				}
			});
			ears.setDaemon(true);
			ears.start();
			try (var world = context.worldBuilder().create()) {
				expect(context, "\"leben\":1.000", "\"feuer\":false", "\"welt\":\"\"");
				world.getServer().runCommand("gamemode survival @a");
				context.waitTicks(80);
				world.getServer().runCommand("damage @p 10");
				expect(context, "\"leben\":0.5");
				world.getServer().runCommand("effect give @p minecraft:poison 20");
				expect(context, "\"gift\":true", "\"wither\":false");
				world.getServer().runCommand("effect clear @p");
				world.getServer().runCommand("effect give @p minecraft:instant_health 1 4");
				world.getServer().runCommand("effect give @p minecraft:wither 20");
				expect(context, "\"gift\":false", "\"wither\":true");
				world.getServer().runCommand("effect clear @p");
				world.getServer().runCommand("effect give @p minecraft:resistance 600 4");
				world.getServer().runCommand("execute as @p at @p run fill ~ ~ ~ ~ ~1 ~ minecraft:powder_snow");
				expect(context, "\"frost\":1.00");
				world.getServer().runCommand("execute as @p at @p run fill ~ ~ ~ ~ ~1 ~ minecraft:lava");
				expect(context, "\"lava\":true", "\"feuer\":true");
				world.getServer().runCommand("experience add @p 5 levels");
				expect(context, "\"level\":5");
				world.getServer().runCommand("execute as @p at @p run fill ~-1 ~ ~-1 ~1 ~3 ~1 minecraft:water");
				expect(context, "\"wasser\":true");
				world.getServer().runCommand("execute as @p in minecraft:the_nether run tp @s 0 200 0");
				expect(context, "\"welt\":\"nether\"");
			}
			expect(context, "{\"spiel\":\"minecraft\"}");
		} catch (java.net.SocketException e) {
			throw new AssertionError(e);
		}
	}

	private void expect(ClientGameTestContext context, String... parts) {
		for (int i = 0; i < 100; i++) {
			String text = last;
			boolean all = true;
			for (String part : parts) all &= text.contains(part);
			if (all) {
				System.out.println("LICHT ok " + text);
				return;
			}
			context.waitTicks(4);
		}
		throw new AssertionError("LICHT erwartet " + String.join(" ", parts) + ", bekommen " + last);
	}
}
